using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Nexit.Application.DTOs.Clientes;
using Nexit.Application.DTOs.Proyectos;
using Nexit.Application.DTOs.SolicitudesEliminacion;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nexit.Infrastructure.Data;

namespace Nexit.Tests.Functional;

/// <summary>
/// Contra Postgres real, lo corregido en la auditoría 2026-12-15: ediciones simultáneas (versión/xmin),
/// rol desde la base, 400 vs 409, no eliminar un cliente que tiene proyectos, y lo que encontró la\r
/// revisión de código del 2026-12-16 (repetidos viejos, fechas viejas, rutas codificadas, 404 en solicitudes ajenas).
/// </summary>
public class AuditoriaFunctionalTests(NexitFunctionalApiFactory factory) : FunctionalTestBase(factory)
{
    private static UpdateClienteDto ComoEdicion(ClienteResponseDto c, string nombre, uint? version) => new()
    {
        Id = c.Id, Nombre = nombre, Estado = c.Estado, Moneda = c.Moneda, Telefonos = c.Telefonos, Emails = c.Emails, Version = version,
    };

    [Fact]
    public async Task Quien_guarda_con_una_version_vieja_recibe_409_conflicto_edicion_y_no_pisa_los_cambios()
    {
        var admin = ClientAs("admin", UsuarioSembradoId("admin"));
        var creado = (await (await admin.PostAsJsonAsync("/api/clientes", new CreateClienteDto { Nombre = $"Concurrencia {Guid.NewGuid():N}" }))
            .Content.ReadFromJsonAsync<ClienteResponseDto>())!;
        Assert.NotEqual(0u, creado.Version);

        // Dos personas abren el mismo cliente (misma versión). La primera guarda y la versión cambia.
        var primera = await admin.PutAsJsonAsync($"/api/clientes/{creado.Id}", ComoEdicion(creado, "Nombre de la primera", creado.Version));
        Assert.Equal(HttpStatusCode.OK, primera.StatusCode);
        var trasPrimera = (await primera.Content.ReadFromJsonAsync<ClienteResponseDto>())!;
        Assert.NotEqual(creado.Version, trasPrimera.Version);

        // La segunda guarda con la versión que cargó: conflicto, y el cambio de la primera se conserva.
        var segunda = await admin.PutAsJsonAsync($"/api/clientes/{creado.Id}", ComoEdicion(creado, "Nombre de la segunda", creado.Version));
        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);
        using var cuerpo = JsonDocument.Parse(await segunda.Content.ReadAsStringAsync());
        Assert.Equal("conflicto_edicion", cuerpo.RootElement.GetProperty("codigo").GetString());
        Assert.Equal("Nombre de la primera", (await admin.GetFromJsonAsync<ClienteResponseDto>($"/api/clientes/{creado.Id}"))!.Nombre);

        // Sin versión se comporta como antes (importaciones, clientes viejos del front).
        var sinVersion = await admin.PutAsJsonAsync($"/api/clientes/{creado.Id}", ComoEdicion(creado, "Sin version", null));
        Assert.Equal(HttpStatusCode.OK, sinVersion.StatusCode);
    }

    [Fact]
    public async Task Datos_invalidos_responden_400_y_conflictos_409()
    {
        var admin = ClientAs("admin", UsuarioSembradoId("admin"));

        // Un estado que no existe es un dato inválido -> 400 (antes 409).
        var estadoInexistente = await admin.PostAsJsonAsync("/api/proyectos", new CrearProyectoDto { Nombre = "X", EstadoId = Guid.NewGuid(), PropuestaEstado = "Enviada" });
        Assert.Equal(HttpStatusCode.BadRequest, estadoInexistente.StatusCode);

        // Fecha del evento antes de la de solicitud -> 400.
        var fechas = await admin.PostAsJsonAsync("/api/proyectos", new CrearProyectoDto
        {
            Nombre = "Fechas", EstadoId = EstadoProyectoId, PropuestaEstado = "Enviada",
            FechaSolicitud = new DateTime(2026, 12, 10), FechaEvento = new DateTime(2026, 12, 1),
        });
        Assert.Equal(HttpStatusCode.BadRequest, fechas.StatusCode);

        // Un nombre de cliente repetido (sin distinguir mayúsculas) -> 400 de validación.
        var nombre = $"Repetido {Guid.NewGuid():N}";
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync("/api/clientes", new CreateClienteDto { Nombre = nombre })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/clientes", new CreateClienteDto { Nombre = nombre.ToUpperInvariant() })).StatusCode);
    }

    [Fact]
    public async Task El_rol_que_vale_es_el_de_la_base_y_no_el_del_token()
    {
        // Token que todavía dice super_admin (emitido antes de que le cambiaran el rol), pero en la
        // base esa persona es admin: no puede usar lo que es solo de la super_admin.
        var super = ClientAs("super_admin", UsuarioSembradoId("super_admin"));
        var cliente = (await (await super.PostAsJsonAsync("/api/clientes", new CreateClienteDto { Nombre = $"Rol viejo {Guid.NewGuid():N}" }))
            .Content.ReadFromJsonAsync<ClienteResponseDto>())!;

        var tokenViejo = ClientAs("super_admin", UsuarioSembradoId("admin"));
        Assert.Equal(HttpStatusCode.Forbidden, (await tokenViejo.DeleteAsync($"/api/clientes/{cliente.Id}")).StatusCode);

        // Y al revés: token de miembro de alguien que en la base ya es admin -> entra como admin.
        var ascendida = ClientAs("miembro", UsuarioSembradoId("admin"));
        Assert.Equal(HttpStatusCode.OK, (await ascendida.GetAsync("/api/solicitudeseliminacion")).StatusCode);
    }

    [Fact]
    public async Task Un_cliente_con_proyectos_no_se_puede_eliminar_y_sin_proyectos_si()
    {
        var super = ClientAs("super_admin", UsuarioSembradoId("super_admin"));
        var cliente = (await (await super.PostAsJsonAsync("/api/clientes", new CreateClienteDto { Nombre = $"Con proyecto {Guid.NewGuid():N}" }))
            .Content.ReadFromJsonAsync<ClienteResponseDto>())!;
        var proyecto = await super.PostAsJsonAsync("/api/proyectos", new CrearProyectoDto { Nombre = $"P {Guid.NewGuid():N}", ClienteId = cliente.Id, EstadoId = EstadoProyectoId, PropuestaEstado = "Enviada" });
        Assert.Equal(HttpStatusCode.Created, proyecto.StatusCode);

        var borrar = await super.DeleteAsync($"/api/clientes/{cliente.Id}");
        Assert.Equal(HttpStatusCode.Conflict, borrar.StatusCode);
        Assert.Contains("Inactivo", await borrar.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await super.GetAsync($"/api/clientes/{cliente.Id}")).StatusCode);

        var sinProyectos = (await (await super.PostAsJsonAsync("/api/clientes", new CreateClienteDto { Nombre = $"Sin proyecto {Guid.NewGuid():N}" }))
            .Content.ReadFromJsonAsync<ClienteResponseDto>())!;
        Assert.Equal(HttpStatusCode.NoContent, (await super.DeleteAsync($"/api/clientes/{sinProyectos.Id}")).StatusCode);
    }

    // --- Hallazgos de la revisión de código (2026-12-16) ---

    private async Task Sql(string sql, params object[] parametros)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NexitDbContext>();
        await db.Database.ExecuteSqlRawAsync(sql, parametros);
    }

    [Fact]
    public async Task Los_nombres_repetidos_de_antes_de_la_regla_se_pueden_seguir_editando_pero_no_se_crean_nuevos()
    {
        var admin = ClientAs("admin", UsuarioSembradoId("admin"));
        var nombre = $"Legado {Guid.NewGuid():N}";
        var a = (await (await admin.PostAsJsonAsync("/api/clientes", new CreateClienteDto { Nombre = nombre })).Content.ReadFromJsonAsync<ClienteResponseDto>())!;
        var b = (await (await admin.PostAsJsonAsync("/api/clientes", new CreateClienteDto { Nombre = nombre + " b" })).Content.ReadFromJsonAsync<ClienteResponseDto>())!;
        // Simula un repetido que ya existía en producción antes de la regla.
        await Sql("UPDATE clientes SET nombre = {0} WHERE id = {1}", nombre.ToUpperInvariant(), b.Id);
        b = (await admin.GetFromJsonAsync<ClienteResponseDto>($"/api/clientes/{b.Id}"))!;

        // Editar B sin cambiarle el nombre funciona (antes daba "Ya existe otro cliente").
        var edicion = ComoEdicion(b, b.Nombre, b.Version);
        edicion.Notas = "solo cambio las notas";
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/clientes/{b.Id}", edicion)).StatusCode);

        // Renombrar otro cliente a ese nombre sí se rechaza.
        var c = (await (await admin.PostAsJsonAsync("/api/clientes", new CreateClienteDto { Nombre = nombre + " c" })).Content.ReadFromJsonAsync<ClienteResponseDto>())!;
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/clientes/{c.Id}", ComoEdicion(c, nombre, null))).StatusCode);
        Assert.NotEqual(a.Id, c.Id);
    }

    [Fact]
    public async Task Un_proyecto_viejo_con_fechas_invertidas_se_puede_editar_pero_no_se_pueden_invertir_al_cambiarlas()
    {
        var admin = ClientAs("admin", UsuarioSembradoId("admin"));
        var creado = (await (await admin.PostAsJsonAsync("/api/proyectos", new CrearProyectoDto
        {
            Nombre = $"Fechas viejas {Guid.NewGuid():N}", EstadoId = EstadoProyectoId, PropuestaEstado = "Enviada",
            FechaSolicitud = new DateTime(2026, 5, 1), FechaEvento = new DateTime(2026, 5, 10),
        })).Content.ReadFromJsonAsync<ProyectoResponseDto>())!;
        await Sql("UPDATE proyectos SET fecha_solicitud = '2026-05-10', fecha_evento = '2026-05-01' WHERE id = {0}", creado.Id);

        ActualizarProyectoDto Edicion(DateTime solicitud, DateTime evento, string notas) => new()
        {
            Id = creado.Id, Nombre = creado.Nombre, EstadoId = EstadoProyectoId, PropuestaEstado = "Enviada",
            FechaSolicitud = solicitud, FechaEvento = evento, Notas = notas,
        };
        // Mismas fechas (invertidas de antes), solo cambian las notas -> se guarda.
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/proyectos/{creado.Id}", Edicion(new DateTime(2026, 5, 10), new DateTime(2026, 5, 1), "notas"))).StatusCode);
        // Cambiar las fechas a otro par invertido -> 400.
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/proyectos/{creado.Id}", Edicion(new DateTime(2026, 6, 10), new DateTime(2026, 6, 1), "notas"))).StatusCode);
    }

    [Theory]
    [InlineData("%2e%2e/%2e%2e/proyectos/otro/secreto.pdf")]
    [InlineData("sub%2Fcarpeta/x.pdf")]
    [InlineData("../otro/x.pdf")]
    public async Task Un_adjunto_registrado_a_mano_no_puede_apuntar_fuera_de_su_carpeta_ni_con_ruta_codificada(string resto)
    {
        var admin = ClientAs("admin", UsuarioSembradoId("admin"));
        var cliente = (await (await admin.PostAsJsonAsync("/api/clientes", new CreateClienteDto { Nombre = $"Rutas {Guid.NewGuid():N}" })).Content.ReadFromJsonAsync<ClienteResponseDto>())!;
        var r = await admin.PostAsJsonAsync($"/api/clientes/{cliente.Id}/adjuntos",
            new CrearClienteAdjuntoDto { Tipo = "file", Nombre = "x.pdf", StoragePath = $"clientes/{cliente.Id}/{resto}" });
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
    }

    [Fact]
    public async Task Una_solicitud_ajena_responde_404_igual_que_una_que_no_existe()
    {
        var admin = ClientAs("admin", UsuarioSembradoId("admin"));
        var cliente = (await (await admin.PostAsJsonAsync("/api/clientes", new CreateClienteDto { Nombre = $"Solicitud ajena {Guid.NewGuid():N}" })).Content.ReadFromJsonAsync<ClienteResponseDto>())!;
        var creada = await admin.PostAsJsonAsync("/api/solicitudeseliminacion", new CrearSolicitudEliminacionDto { TipoEntidad = "cliente", EntidadId = cliente.Id, Motivo = "prueba" });
        Assert.Equal(HttpStatusCode.Created, creada.StatusCode);
        var id = (await creada.Content.ReadFromJsonAsync<SolicitudEliminacionResponseDto>())!.Id;

        var miembro = ClientAs("miembro", UsuarioSembradoId("miembro"));
        Assert.Equal(HttpStatusCode.NotFound, (await miembro.GetAsync($"/api/solicitudeseliminacion/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await miembro.GetAsync($"/api/solicitudeseliminacion/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/solicitudeseliminacion/{id}")).StatusCode);
    }
}
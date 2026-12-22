using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Nexit.Application.DTOs.Clientes;
using Nexit.Application.DTOs.Proveedores;
using Nexit.Application.DTOs.Proyectos;
using Nexit.Core.Entities;
using Nexit.Infrastructure.Data;

namespace Nexit.Tests.Functional;

/// <summary>
/// Lo que se hizo en la capacitación, contra Postgres real: registrar cliente, proveedor y proyecto
/// (Colombia y México). Al guardar un proveedor, el presupuesto y la cobertura chocaban con los CHECK de
/// la base y salía "La operación no pudo completarse por una restricción de datos".
/// </summary>
public class CapacitacionFunctionalTests(NexitFunctionalApiFactory factory) : FunctionalTestBase(factory)
{
    private async Task<(Guid Pais, Guid Region, Guid Ciudad, Guid Categoria)> SembrarCatalogosAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NexitDbContext>();
        var sufijo = Guid.NewGuid().ToString("N");
        var pais = new Pais { Nombre = $"México {sufijo}", EtiquetaRegion = "Estado" };
        var region = new Region { Nombre = "Jalisco", Pais = pais };
        var ciudad = new Ciudad { Nombre = "Guadalajara", Region = region };
        var categoria = new CategoriaProveedor { Nombre = $"Audiovisual {sufijo}" };
        db.AddRange(pais, region, ciudad, categoria);
        await db.SaveChangesAsync();
        return (pais.Id, region.Id, ciudad.Id, categoria.Id);
    }

    private static async Task AssertStatus(HttpStatusCode esperado, HttpResponseMessage r) =>
        Assert.True(esperado == r.StatusCode, $"Se esperaba {(int)esperado} y llegó {(int)r.StatusCode}: {await r.Content.ReadAsStringAsync()}");

    [Theory]
    // Las cuatro opciones tal como las mandaba el formulario ("(< 20k)" con espacio) y como las guarda la base.
    [InlineData("$ Bajo (< 20k)", "$ Bajo (<20k)")]
    [InlineData("$$ Medio (20k–100k)", "$$ Medio (20k–100k)")]
    [InlineData("$$$ Alto (100k–500k)", "$$$ Alto (100k–500k)")]
    [InlineData("$$$$ Premium (> 500k)", "$$$$ Premium (>500k)")]
    [InlineData("$ Bajo (<20k)", "$ Bajo (<20k)")]
    [InlineData("", null)]
    public async Task Proveedor_se_guarda_con_cualquier_presupuesto_del_formulario(string enviado, string? guardado)
    {
        var admin = ClientAs("admin");
        var (pais, region, ciudad, categoria) = await SembrarCatalogosAsync();
        var r = await admin.PostAsJsonAsync("/api/proveedores", new CreateProveedorDto
        {
            Nombre = $"Prov {Guid.NewGuid():N}", PaisId = pais, RegionId = region, CiudadId = ciudad, CategoriaId = categoria,
            Presupuesto = enviado, CostoReferenciaValor = 1500000.50m, Moneda = "MXN", Score = 3,
        });
        await AssertStatus(HttpStatusCode.Created, r);
        Assert.Equal(guardado, (await r.Content.ReadFromJsonAsync<ProveedorResponseDto>())!.Presupuesto);
    }

    [Theory]
    [InlineData("nacional", "Nacional")]
    [InlineData("Solo su ciudad", "Solo ciudad")]
    [InlineData("Regional ", "Regional")]
    [InlineData("", null)]
    public async Task Proveedor_se_guarda_con_la_cobertura_escrita_de_otra_forma(string enviado, string? guardado)
    {
        var admin = ClientAs("admin");
        var (pais, _, _, categoria) = await SembrarCatalogosAsync();
        var r = await admin.PostAsJsonAsync("/api/proveedores", new CreateProveedorDto { Nombre = $"Prov {Guid.NewGuid():N}", PaisId = pais, CategoriaId = categoria, Cobertura = enviado });
        await AssertStatus(HttpStatusCode.Created, r);
        var creado = (await r.Content.ReadFromJsonAsync<ProveedorResponseDto>())!;
        Assert.Equal(guardado, creado.Cobertura);

        var editado = await admin.PutAsJsonAsync($"/api/proveedores/{creado.Id}", new UpdateProveedorDto { Id = creado.Id, Nombre = creado.Nombre, PaisId = pais, CategoriaId = categoria, Cobertura = enviado, Presupuesto = "$ Bajo (< 20k)", Version = creado.Version });
        await AssertStatus(HttpStatusCode.OK, editado);
    }

    [Fact]
    public async Task Un_presupuesto_o_cobertura_desconocidos_dicen_que_campo_esta_mal()
    {
        var admin = ClientAs("admin");
        var (pais, _, _, categoria) = await SembrarCatalogosAsync();
        var r = await admin.PostAsJsonAsync("/api/proveedores", new CreateProveedorDto { Nombre = $"Prov {Guid.NewGuid():N}", PaisId = pais, CategoriaId = categoria, Presupuesto = "50 millones", Cobertura = "Toda Colombia" });
        await AssertStatus(HttpStatusCode.BadRequest, r);
        var cuerpo = await r.Content.ReadAsStringAsync();
        Assert.Contains("Presupuesto", cuerpo);
        Assert.Contains("Cobertura", cuerpo);
    }

    [Fact]
    public async Task Cliente_y_proyecto_de_mexico_se_guardan_con_todos_los_datos()
    {
        var admin = ClientAs("admin");
        var (pais, region, ciudad, _) = await SembrarCatalogosAsync();
        var rc = await admin.PostAsJsonAsync("/api/clientes", new CreateClienteDto
        {
            Nombre = $"Cliente {Guid.NewGuid():N}", Estado = "Prospecto", PaisId = pais, RegionId = region, CiudadId = ciudad, Ciudad = "Guadalajara",
            Direccion = "Av. Vallarta 1000", Contacto = "Ana", CargoContacto = "Compras", ValorReferenciaMonto = 250000.75m, Moneda = "MXN",
            Telefonos = [new() { Telefono = "+52 33 1234 5678", Etiqueta = "" }], Emails = [new() { Email = $"{Guid.NewGuid():N}@cliente.mx", Etiqueta = "" }],
        });
        await AssertStatus(HttpStatusCode.Created, rc);
        var cliente = (await rc.Content.ReadFromJsonAsync<ClienteResponseDto>())!;

        // JSON tal como lo arma el formulario del front (fechas sin hora, listas de opciones del sistema).
        foreach (var propuesta in new[] { "No enviada", "En proceso", "Enviada" })
        {
            var rp = await admin.PostAsJsonAsync("/api/proyectos", new
            {
                nombre = $"Proyecto {Guid.NewGuid():N}", clienteId = cliente.Id, contactoProyecto = "Ana", tipoProyecto = "Corporativo", prioridad = "Alta",
                ciudad = "Guadalajara", sedeNext = "México", fechaSolicitud = "2026-12-01", fechaEvento = "2027-02-10", estadoId = EstadoProyectoId,
                porcentajeAvance = 0, propuestaEstado = propuesta, valor = 1500000.50, moneda = "MXN", pagado = true, fechaPago = "2026-12-20",
                gerenteId = UsuarioSembradoId("manager"), equipo = new[] { new { rol = "", nombre = "Luis" }, new { rol = "Producción", nombre = "Eva" } }, proveedorIds = Array.Empty<Guid>(),
            });
            await AssertStatus(HttpStatusCode.Created, rp);
            var p = (await rp.Content.ReadFromJsonAsync<ProyectoResponseDto>())!;
            var ed = await admin.PutAsJsonAsync($"/api/proyectos/{p.Id}", p);
            await AssertStatus(HttpStatusCode.OK, ed);
        }
    }
}

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Nexit.Application.DTOs.Catalogos;
using Nexit.Application.DTOs.Clientes;
using Nexit.Application.DTOs.SolicitudesEliminacion;

namespace Nexit.Tests.Functional;

/// <summary>Errores que solo salieron al recorrer la app contra una base real (auditoría 2026-12-22).</summary>
public class AuditoriaCompletaFunctionalTests(NexitFunctionalApiFactory factory) : FunctionalTestBase(factory)
{
    private const string Estados = "/api/catalogos/estados-proyecto";
    private const string Etapas = "/api/catalogos/etapas-cliente";

    // Usuario propio en cada prueba: el límite de 100 solicitudes por minuto es por usuario y el sembrado lo comparten todas.
    private async Task<HttpClient> ClientePropioAsync(string rol) => ClientAs(rol, await CrearUsuarioAdicionalAsync(rol));

    private static async Task<T> Leer<T>(HttpResponseMessage r)
    {
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {await r.Content.ReadAsStringAsync()}");
        return (await r.Content.ReadFromJsonAsync<T>())!;
    }

    [Fact]
    public async Task Agregar_un_estado_en_un_orden_ocupado_corre_los_siguientes()
    {
        var admin = await ClientePropioAsync("admin");
        var a = await Leer<EstadoProyectoDto>(await admin.PostAsJsonAsync(Estados, new CrearEstadoProyectoDto("Orden A", 1, 500)));
        var b = await Leer<EstadoProyectoDto>(await admin.PostAsJsonAsync(Estados, new CrearEstadoProyectoDto("Orden B", 1, 501)));
        var nuevo = await Leer<EstadoProyectoDto>(await admin.PostAsJsonAsync(Estados, new CrearEstadoProyectoDto("Orden Nuevo", 1, 501)));

        var lista = (await admin.GetFromJsonAsync<List<EstadoProyectoDto>>(Estados))!;
        Assert.Equal(new short[] { 500, 501, 502 }, new[] { a.Id, nuevo.Id, b.Id }.Select(id => lista.Single(x => x.Id == id).Orden));
        foreach (var id in new[] { a.Id, b.Id, nuevo.Id }) Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{Estados}/{id}")).StatusCode);
    }

    [Fact]
    public async Task Mover_un_estado_o_una_etapa_intercambia_el_orden_con_su_vecino()
    {
        var admin = await ClientePropioAsync("admin");
        var a = await Leer<EstadoProyectoDto>(await admin.PostAsJsonAsync(Estados, new CrearEstadoProyectoDto("Mover A", 1, 600)));
        var b = await Leer<EstadoProyectoDto>(await admin.PostAsJsonAsync(Estados, new CrearEstadoProyectoDto("Mover B", 1, 601)));
        await Leer<EstadoProyectoDto>(await admin.PutAsJsonAsync($"{Estados}/{a.Id}", new CrearEstadoProyectoDto("Mover A", 1, 601)));
        await Leer<EstadoProyectoDto>(await admin.PutAsJsonAsync($"{Estados}/{b.Id}", new CrearEstadoProyectoDto("Mover B", 1, 600)));
        var lista = (await admin.GetFromJsonAsync<List<EstadoProyectoDto>>(Estados))!;
        Assert.Equal((601, 600), (lista.Single(x => x.Id == a.Id).Orden, lista.Single(x => x.Id == b.Id).Orden));

        var c = await Leer<EtapaClienteDto>(await admin.PostAsJsonAsync(Etapas, new CrearEtapaClienteDto("Etapa C", 700, 10)));
        var d = await Leer<EtapaClienteDto>(await admin.PostAsJsonAsync(Etapas, new CrearEtapaClienteDto("Etapa D", 701, 20)));
        await Leer<EtapaClienteDto>(await admin.PutAsJsonAsync($"{Etapas}/{d.Id}", new CrearEtapaClienteDto("Etapa D", 700, 25)));
        var etapas = (await admin.GetFromJsonAsync<List<EtapaClienteDto>>(Etapas))!;
        Assert.Equal((701, 700, 25), (etapas.Single(x => x.Id == c.Id).Orden, etapas.Single(x => x.Id == d.Id).Orden, etapas.Single(x => x.Id == d.Id).PorcentajeProceso));

        foreach (var ruta in new[] { $"{Estados}/{a.Id}", $"{Estados}/{b.Id}", $"{Etapas}/{c.Id}", $"{Etapas}/{d.Id}" }) await admin.DeleteAsync(ruta);
    }

    [Theory]
    [InlineData("falso.pdf", "MZ esto es un programa")]
    [InlineData("falso.xlsx", "<html></html>")]
    [InlineData("corto.pdf", "a")]
    public async Task Un_archivo_renombrado_no_se_acepta_como_pdf_o_excel(string nombre, string contenido)
    {
        var admin = await ClientePropioAsync("super_admin");
        var cliente = await Leer<ClienteResponseDto>(await admin.PostAsJsonAsync("/api/clientes", new CreateClienteDto { Nombre = $"Adjuntos {Guid.NewGuid():N}" }));
        using var form = new MultipartFormDataContent();
        var parte = new ByteArrayContent(Encoding.UTF8.GetBytes(contenido));
        parte.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(parte, "archivo", nombre);

        var r = await admin.PostAsync($"/api/clientes/{cliente.Id}/adjuntos/subir", form);

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Contains("no corresponde", await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Los_avisos_de_eliminacion_dicen_de_que_registro_se_trata()
    {
        var admin = await ClientePropioAsync("super_admin");
        var miembro = await ClientePropioAsync("miembro");
        var nombre = $"Aviso {Guid.NewGuid():N}";
        var cliente = await Leer<ClienteResponseDto>(await admin.PostAsJsonAsync("/api/clientes", new CreateClienteDto { Nombre = nombre }));
        var solicitud = await Leer<SolicitudEliminacionResponseDto>(await miembro.PostAsJsonAsync("/api/solicitudeseliminacion",
            new CrearSolicitudEliminacionDto { TipoEntidad = "cliente", EntidadId = cliente.Id, Motivo = "Repetido" }));
        Assert.Contains(nombre, await admin.GetStringAsync("/api/notificaciones"));

        await Leer<SolicitudEliminacionResponseDto>(await admin.PutAsJsonAsync($"/api/solicitudeseliminacion/{solicitud.Id}/rechazar", new RevisionSolicitudDto { Comentario = "Se queda" }));
        Assert.Contains(nombre, await miembro.GetStringAsync("/api/notificaciones"));
    }
}

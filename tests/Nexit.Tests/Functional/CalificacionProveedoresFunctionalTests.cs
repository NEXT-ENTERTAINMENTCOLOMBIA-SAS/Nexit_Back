using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Nexit.Application.DTOs.Historial;
using Nexit.Application.DTOs.Proveedores;
using Nexit.Application.DTOs.Proyectos;
using Nexit.Core.Entities;
using Nexit.Infrastructure.Data;

namespace Nexit.Tests.Functional;

/// <summary>Las estrellas por proyecto se guardan, se promedian y sobreviven a editar el proyecto, contra Postgres real.</summary>
public class CalificacionProveedoresFunctionalTests(NexitFunctionalApiFactory factory) : FunctionalTestBase(factory)
{
    private readonly NexitFunctionalApiFactory _factory = factory;

    private async Task<Guid> CrearProveedorAsync(int? score = null)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NexitDbContext>();
        var pais = new Pais { Nombre = $"País {Guid.NewGuid():N}" };
        var categoria = new CategoriaProveedor { Nombre = $"Cat {Guid.NewGuid():N}" };
        var proveedor = new Proveedor { Nombre = $"Prov {Guid.NewGuid():N}", PaisId = pais.Id, CategoriaId = categoria.Id, Score = score };
        db.AddRange(pais, categoria);
        await db.SaveChangesAsync();
        db.Add(proveedor);
        await db.SaveChangesAsync();
        return proveedor.Id;
    }

    private async Task<ProyectoResponseDto> CrearProyectoAsync(HttpClient pm, params Guid[] proveedores)
    {
        var r = await pm.PostAsJsonAsync("/api/proyectos", new CrearProyectoDto { Nombre = $"Proy {Guid.NewGuid():N}", EstadoId = EstadoProyectoId, ProveedorIds = [.. proveedores] });
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        return (await r.Content.ReadFromJsonAsync<ProyectoResponseDto>())!;
    }

    private static Task<HttpResponseMessage> Calificar(HttpClient c, Guid proyecto, Guid proveedor, int? nota) =>
        c.PutAsJsonAsync($"/api/proyectos/{proyecto}/proveedores/{proveedor}/calificacion", new CalificarProveedorDto { Calificacion = nota });

    [Fact]
    public async Task El_promedio_se_calcula_con_cada_proyecto_y_vuelve_al_score_manual_al_quitarlas()
    {
        var pm = ClientAs("manager");
        var prov = await CrearProveedorAsync(score: 2);
        var a = await CrearProyectoAsync(pm, prov);
        var b = await CrearProyectoAsync(pm, prov);

        Assert.Equal(HttpStatusCode.OK, (await Calificar(pm, a.Id, prov, 5)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Calificar(pm, b.Id, prov, 4)).StatusCode);

        var uno = await pm.GetFromJsonAsync<ProveedorResponseDto>($"/api/proveedores/{prov}");
        Assert.Equal(4.5m, uno!.ScoreProyectos);
        Assert.Equal(2, uno.ProyectosCalificados);
        Assert.Equal(2, uno.Score);
        var enLista = (await pm.GetFromJsonAsync<List<ProveedorResponseDto>>("/api/proveedores"))!.Single(x => x.Id == prov);
        Assert.Equal(4.5m, enLista.ScoreProyectos);
        Assert.Equal(2, (await pm.GetFromJsonAsync<List<HistorialCambioResponseDto>>($"/api/historial/proveedor/{prov}"))!.Count(x => x.Campo == "calificación por proyecto"));

        await Calificar(pm, a.Id, prov, null);
        await Calificar(pm, b.Id, prov, null);
        Assert.Null((await pm.GetFromJsonAsync<ProveedorResponseDto>($"/api/proveedores/{prov}"))!.ScoreProyectos);
    }

    [Fact]
    public async Task Editar_el_proyecto_y_cambiar_sus_proveedores_conserva_las_calificaciones()
    {
        var pm = ClientAs("manager");
        var (queda, sale, entra) = (await CrearProveedorAsync(), await CrearProveedorAsync(), await CrearProveedorAsync());
        var proy = await CrearProyectoAsync(pm, queda, sale);
        await Calificar(pm, proy.Id, queda, 5);
        await Calificar(pm, proy.Id, sale, 1);

        var r = await pm.PutAsJsonAsync($"/api/proyectos/{proy.Id}", new ActualizarProyectoDto { Nombre = proy.Nombre + " editado", EstadoId = proy.EstadoId, GerenteId = proy.GerenteId, Version = proy.Version, ProveedorIds = [queda, entra] });
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());

        var leido = await pm.GetFromJsonAsync<ProyectoResponseDto>($"/api/proyectos/{proy.Id}");
        Assert.Equal(new[] { queda, entra }.Order(), leido!.ProveedorIds.Order());
        var nota = Assert.Single(leido.CalificacionesProveedores);
        Assert.Equal((queda, 5), (nota.ProveedorId, nota.Calificacion));
        Assert.Equal(0, (await pm.GetFromJsonAsync<ProveedorResponseDto>($"/api/proveedores/{sale}"))!.ProyectosCalificados);
    }

    [Fact]
    public async Task Solo_califica_el_pm_del_proyecto_o_un_admin()
    {
        var prov = await CrearProveedorAsync();
        var proy = await CrearProyectoAsync(ClientAs("manager"), prov);
        var otroPm = await CrearUsuarioAdicionalAsync("manager");

        Assert.Equal(HttpStatusCode.Forbidden, (await Calificar(ClientAs("miembro"), proy.Id, prov, 3)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Calificar(ClientAs("manager", otroPm), proy.Id, prov, 3)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Calificar(ClientAs("admin"), proy.Id, prov, 3)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Calificar(ClientAs("admin"), proy.Id, prov, 6)).StatusCode);
    }
}

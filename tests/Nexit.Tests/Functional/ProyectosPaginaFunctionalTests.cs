using System.Net.Http.Json;
using Nexit.Application.DTOs.Proyectos;

namespace Nexit.Tests.Functional;

/// <summary>El listado paginado de proyectos filtra y cuenta en la base real (no en memoria).</summary>
public class ProyectosPaginaFunctionalTests(NexitFunctionalApiFactory factory) : FunctionalTestBase(factory)
{
    [Fact]
    public async Task La_pagina_filtra_por_texto_y_tipo_y_respeta_el_tamano()
    {
        var admin = ClientAs("admin");
        var marca = $"PagTest{Guid.NewGuid():N}"[..14];
        for (var i = 0; i < 3; i++)
            Assert.True((await admin.PostAsJsonAsync("/api/proyectos", new CrearProyectoDto { Nombre = $"{marca} {i}", EstadoId = EstadoProyectoId, TipoProyecto = i == 0 ? "Corporativo" : "Evento social", PropuestaEstado = "No enviada" })).IsSuccessStatusCode);

        var todos = await admin.GetFromJsonAsync<ProyectosPaginaDto>($"/api/proyectos/pagina?q={marca}&pageSize=2");
        Assert.NotNull(todos);
        Assert.Equal(3, todos!.Total);
        Assert.Equal(2, todos.Items.Count);

        var segunda = await admin.GetFromJsonAsync<ProyectosPaginaDto>($"/api/proyectos/pagina?q={marca}&pageSize=2&page=2");
        Assert.Single(segunda!.Items);

        var corporativos = await admin.GetFromJsonAsync<ProyectosPaginaDto>($"/api/proyectos/pagina?q={marca}&tipo=Corporativo");
        Assert.Equal(1, corporativos!.Total);

        Assert.True(todos.Resumen.Total >= 3);
        Assert.True(todos.Resumen.SinProveedor >= 3);
        Assert.True(todos.Resumen.SinGerente >= 0);

        var sinProveedor = await admin.GetFromJsonAsync<ProyectosPaginaDto>($"/api/proyectos/pagina?q={marca}&alerta=sinProveedor");
        Assert.Equal(3, sinProveedor!.Total);
        var proximos = await admin.GetFromJsonAsync<ProyectosPaginaDto>($"/api/proyectos/pagina?q={marca}&alerta=proximos7");
        Assert.Equal(0, proximos!.Total);
    }

    [Fact]
    public async Task Evento_en_7_dias_cuenta_el_de_hoy_y_no_el_del_octavo_dia()
    {
        var admin = ClientAs("admin");
        var marca = $"Sem{Guid.NewGuid():N}"[..14];
        var hoy = Nexit.Core.Utils.RangoFechas.Hoy(DateTime.UtcNow);
        var antes = await admin.GetFromJsonAsync<ProyectosPaginaDto>("/api/proyectos/pagina?pageSize=1");
        foreach (var dias in new[] { -1, 0, 6, 7 })
            Assert.True((await admin.PostAsJsonAsync("/api/proyectos", new CrearProyectoDto { Nombre = $"{marca} {dias}", EstadoId = EstadoProyectoId, FechaEvento = hoy.AddDays(dias), PropuestaEstado = "No enviada" })).IsSuccessStatusCode);

        var semana = await admin.GetFromJsonAsync<ProyectosPaginaDto>($"/api/proyectos/pagina?q={marca}&alerta=proximos7");
        Assert.Equal(new[] { $"{marca} 0", $"{marca} 6" }, semana!.Items.Select(x => x.Nombre).Order());
        Assert.Equal(antes!.Resumen.Proximos7Dias + 2, semana.Resumen.Proximos7Dias);
    }

    [Fact]
    public void Hoy_es_el_dia_de_Colombia_aunque_en_UTC_ya_sea_manana() =>
        Assert.Equal(new DateTime(2026, 12, 22, 0, 0, 0, DateTimeKind.Utc), Nexit.Core.Utils.RangoFechas.Hoy(new DateTime(2026, 12, 23, 1, 30, 0, DateTimeKind.Utc)));

    [Fact]
    public async Task Los_comodines_del_texto_se_tratan_como_literales()
    {
        var admin = ClientAs("admin");
        var r = await admin.GetFromJsonAsync<ProyectosPaginaDto>("/api/proyectos/pagina?q=%25&pageSize=5");
        Assert.Equal(0, r!.Total);
    }
}

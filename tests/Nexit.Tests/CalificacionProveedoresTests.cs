using Moq;
using Nexit.Application.UseCases.Proyectos;
using Nexit.Core.Constants;
using Nexit.Core.Entities;
using Nexit.Core.Exceptions;
using Nexit.Core.Interfaces;
using Nexit.Core.Utils;

namespace Nexit.Tests;

/// <summary>Estrellas del proveedor calculadas con lo que lo califican en cada proyecto.</summary>
public class CalificacionProveedoresTests
{
    private static Proveedor Con(int? score, params int?[] notas) => new()
    {
        Nombre = "Sonido", Score = score, Proyectos = notas.Select(n => new ProyectoProveedor { Calificacion = n }).ToList()
    };

    [Fact]
    public void Sin_calificaciones_vale_el_score_puesto_a_mano()
    {
        var p = Con(4, null, null);
        Assert.Null(PuntuacionProveedor.PromedioProyectos(p));
        Assert.Equal(0, PuntuacionProveedor.ProyectosCalificados(p));
        Assert.Equal(4m, PuntuacionProveedor.Vigente(p));
    }

    [Fact]
    public void Promedia_solo_los_proyectos_calificados_con_un_decimal()
    {
        var p = Con(1, 5, 4, 4, null);
        Assert.Equal(4.3m, PuntuacionProveedor.PromedioProyectos(p));
        Assert.Equal(3, PuntuacionProveedor.ProyectosCalificados(p));
        Assert.Equal(4.3m, PuntuacionProveedor.Vigente(p));
    }

    [Fact]
    public void La_prioridad_usa_el_promedio_de_los_proyectos_y_no_el_score_a_mano()
    {
        var ahora = new DateTime(2026, 12, 22, 0, 0, 0, DateTimeKind.Utc);
        var r = PrioridadProveedorCalculador.Calcular(Con(5, 1, 2), ahora.AddDays(-1), ahora);
        Assert.Contains(r.Razones, x => x.Contains("Score bajo (1.5/5)"));
    }

    private static readonly Guid Pm = Guid.NewGuid();

    private static (CalificarProveedorProyectoUseCase, ProyectoProveedor, Mock<IUnitOfWork>, Guid) Preparar()
    {
        var asignado = new ProyectoProveedor { ProveedorId = Guid.NewGuid() };
        var proyecto = new Proyecto { Id = Guid.NewGuid(), Nombre = "Feria", GerenteId = Pm, Proveedores = [asignado] };
        var repo = new Mock<IProyectoRepository>();
        repo.Setup(x => x.GetByIdAsync(proyecto.Id, It.IsAny<CancellationToken>())).ReturnsAsync(proyecto);
        var uow = new Mock<IUnitOfWork>();
        return (new CalificarProveedorProyectoUseCase(repo.Object, Mock.Of<IProveedorRepository>(), Mock.Of<IHistorialCambioRepository>(), uow.Object), asignado, uow, proyecto.Id);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public async Task Fuera_de_1_a_5_no_se_acepta(int nota)
    {
        var (caso, asignado, _, id) = Preparar();
        await Assert.ThrowsAsync<DatosInvalidosException>(() => caso.ExecuteAsync(id, asignado.ProveedorId, nota, Pm, Roles.Manager));
    }

    [Theory]
    [InlineData(Roles.Miembro)]
    [InlineData(Roles.Manager)]
    public async Task Quien_no_es_el_pm_del_proyecto_no_puede_calificar(string rol)
    {
        var (caso, asignado, uow, id) = Preparar();
        await Assert.ThrowsAsync<ForbiddenOperationException>(() => caso.ExecuteAsync(id, asignado.ProveedorId, 4, Guid.NewGuid(), rol));
        uow.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Un_admin_tambien_puede_y_repetir_la_misma_nota_no_guarda_otra_vez()
    {
        var (caso, asignado, uow, id) = Preparar();
        await caso.ExecuteAsync(id, asignado.ProveedorId, 4, Guid.NewGuid(), Roles.Admin);
        await caso.ExecuteAsync(id, asignado.ProveedorId, 4, Guid.NewGuid(), Roles.Admin);
        Assert.Equal(4, asignado.Calificacion);
        uow.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Un_proveedor_que_no_esta_en_el_proyecto_no_se_califica()
    {
        var (caso, _, _, id) = Preparar();
        await Assert.ThrowsAsync<DatosInvalidosException>(() => caso.ExecuteAsync(id, Guid.NewGuid(), 4, Pm, Roles.Manager));
    }
}

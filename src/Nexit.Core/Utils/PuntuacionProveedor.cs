using Nexit.Core.Entities;

namespace Nexit.Core.Utils;

/// <summary>
/// Estrellas de un proveedor a partir de cómo lo calificaron en cada proyecto (Alicia, 2026-12-22).
/// Es el promedio simple de las calificaciones por proyecto, con un decimal. No se guarda: se calcula
/// al leer, así nunca queda desactualizado si se borra un proyecto o se cambia una calificación.
/// Mientras nadie lo haya calificado en un proyecto vale <see cref="Proveedor.Score"/>, el valor
/// puesto a mano, que se conserva intacto.
/// Requiere que el repositorio haya cargado <see cref="Proveedor.Proyectos"/>.
/// </summary>
public static class PuntuacionProveedor
{
    public static int ProyectosCalificados(Proveedor proveedor) => proveedor.Proyectos.Count(x => x.Calificacion.HasValue);

    /// <summary>Promedio de las calificaciones por proyecto, o null si todavía no hay ninguna.</summary>
    public static decimal? PromedioProyectos(Proveedor proveedor)
    {
        var notas = proveedor.Proyectos.Where(x => x.Calificacion.HasValue).Select(x => (decimal)x.Calificacion!.Value).ToList();
        return notas.Count == 0 ? null : Math.Round(notas.Average(), 1, MidpointRounding.AwayFromZero);
    }

    /// <summary>La puntuación que vale: el promedio de los proyectos o, si no hay, la puesta a mano.</summary>
    public static decimal? Vigente(Proveedor proveedor) => PromedioProyectos(proveedor) ?? proveedor.Score;
}

namespace Nexit.Core.Entities;

public class ProyectoProveedor
{
    public Guid ProyectoId { get; set; }
    public Guid ProveedorId { get; set; }
    /// <summary>Estrellas (1 a 5) que el Project Manager le dio al proveedor por su trabajo en ESTE proyecto; null si aún no lo califica. El promedio de todas es la puntuación del proveedor, ver <see cref="Utils.PuntuacionProveedor"/>.</summary>
    public int? Calificacion { get; set; }
    public Guid? CalificadoPor { get; set; }
    public DateTime? CalificadoEn { get; set; }
    public Proyecto Proyecto { get; set; } = null!;
    public Proveedor Proveedor { get; set; } = null!;
}

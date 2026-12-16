namespace Nexit.Application.DTOs.Clientes;

public class UpdateClienteDto : CreateClienteDto
{
    public Guid Id { get; set; }
    /// <summary>Versión que el front cargó (ver Cliente.Version). Opcional: si viene y ya no coincide, 409 conflicto_edicion.</summary>
    public uint? Version { get; set; }
}

using Nexit.Core.Entities;

namespace Nexit.Core.Interfaces;

public interface IClienteRepository : IRepository<Cliente>
{
    Task<bool> ExistsByEmailAsync(string email, Guid? excludedId = null, CancellationToken cancellationToken = default);
    Task<Cliente?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);
    /// <summary>Busca un cliente por nombre exacto (sin distinguir mayúsculas) -- para la importación masiva de proyectos (docs/31), donde el Excel trae el nombre del cliente, no su Id.</summary>
    Task<Guid?> FindIdPorNombreAsync(string nombre, CancellationToken cancellationToken = default);
    /// <summary>True si otro cliente ya usa ese nombre (sin distinguir mayúsculas). Al editar (<paramref name="excluirId"/>) solo cuenta si el registro cambia de nombre: los repetidos de antes de esta regla se pueden seguir editando.</summary>
    Task<bool> NombreOcupadoAsync(string nombre, Guid? excluirId, CancellationToken cancellationToken = default);
    /// <summary>Cuántos proyectos tienen asignado este cliente -- un cliente con proyectos no se puede eliminar.</summary>
    Task<int> ContarProyectosAsync(Guid clienteId, CancellationToken cancellationToken = default);
}

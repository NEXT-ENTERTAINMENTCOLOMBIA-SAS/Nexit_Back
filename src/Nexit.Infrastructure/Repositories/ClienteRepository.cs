using Microsoft.EntityFrameworkCore;
using Nexit.Core.Entities;
using Nexit.Core.Interfaces;
using Nexit.Infrastructure.Data;

namespace Nexit.Infrastructure.Repositories;

public class ClienteRepository(NexitDbContext context) : Repository<Cliente>(context), IClienteRepository
{
    // Emails ahora es una lista (ClienteEmail, ver docs/34) -- "existe por email" es "algún correo de
    // algún cliente coincide", y GetByEmailAsync busca el cliente dueño de ese correo dentro de su lista.
    public Task<bool> ExistsByEmailAsync(string email, Guid? excludedId = null, CancellationToken cancellationToken = default) =>
        DbSet.AnyAsync(x => x.Emails.Any(m => m.Email.ToLower() == email.ToLower()) && (!excludedId.HasValue || x.Id != excludedId), cancellationToken);
    public Task<Cliente?> GetByEmailAsync(string email, CancellationToken cancellationToken = default) =>
        DbSet.Include(x => x.Telefonos).Include(x => x.Emails).FirstOrDefaultAsync(x => x.Emails.Any(m => m.Email.ToLower() == email.ToLower()), cancellationToken);
    public async Task<Guid?> FindIdPorNombreAsync(string nombre, CancellationToken cancellationToken = default) =>
        (await DbSet.AsNoTracking().FirstOrDefaultAsync(x => x.Nombre.ToLower() == nombre.Trim().ToLower(), cancellationToken))?.Id;
    public async Task<bool> NombreOcupadoAsync(string nombre, Guid? excluirId, CancellationToken cancellationToken = default)
    {
        var n = nombre.Trim().ToLower();
        if (excluirId is { } id)
        {
            // Si conserva su nombre actual, no se le exige nada (puede haber repetidos de antes de la regla).
            if (await DbSet.AnyAsync(x => x.Id == id && x.Nombre.ToLower() == n, cancellationToken)) return false;
            return await DbSet.AnyAsync(x => x.Id != id && x.Nombre.ToLower() == n, cancellationToken);
        }
        return await DbSet.AnyAsync(x => x.Nombre.ToLower() == n, cancellationToken);
    }
    public Task<int> ContarProyectosAsync(Guid clienteId, CancellationToken cancellationToken = default) =>
        context.Proyectos.CountAsync(p => p.ClienteId == clienteId, cancellationToken);
    public override Task<Cliente?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        DbSet.Include(x => x.Telefonos).Include(x => x.Emails).FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    // Include(x => x.Proyectos) agregado para el endpoint de prioridad (docs/24) -- necesita el
    // CreatedAt y EstadoId de los proyectos de cada cliente (recencia + cuántos están activos).
    public override async Task<IReadOnlyList<Cliente>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().Include(x => x.Telefonos).Include(x => x.Emails).Include(x => x.Proyectos).OrderBy(x => x.Nombre).ToListAsync(cancellationToken);
}

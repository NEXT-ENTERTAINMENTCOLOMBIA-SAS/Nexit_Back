using Microsoft.EntityFrameworkCore;
using Nexit.Core.Entities;
using Nexit.Core.Interfaces;
using Nexit.Infrastructure.Data;

namespace Nexit.Infrastructure.Repositories;

public class UsuarioRepository(NexitDbContext context) : Repository<Usuario>(context), IUsuarioRepository
{
    public Task<bool> ExistsByEmailAsync(string email, Guid? excludedId = null, CancellationToken cancellationToken = default) =>
        DbSet.AnyAsync(x => x.Email.ToLower() == email.ToLower() && (!excludedId.HasValue || x.Id != excludedId), cancellationToken);

    public Task<Usuario?> GetByEmailAsync(string email, CancellationToken cancellationToken = default) =>
        DbSet.AsNoTracking().FirstOrDefaultAsync(x => x.Email.ToLower() == email.ToLower(), cancellationToken);
    public override async Task<IReadOnlyList<Usuario>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().OrderBy(x => x.Nombre).ToListAsync(cancellationToken);

    public async Task<bool?> EstaActivoAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().Where(x => x.Id == id).Select(x => (bool?)x.Activo).FirstOrDefaultAsync(cancellationToken);

    public async Task<string?> GetRolAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().Where(x => x.Id == id).Select(x => x.Rol).FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<Usuario>> GetInactivosDesdeAsync(DateTime limite, CancellationToken cancellationToken = default) =>
        await DbSet.Where(x => !x.Activo && x.FechaDesactivacion != null && x.FechaDesactivacion <= limite).ToListAsync(cancellationToken);
}

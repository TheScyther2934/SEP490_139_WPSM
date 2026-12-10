using Microsoft.EntityFrameworkCore;
using Application.UseCases.Resources;
using Domain.Entities;
using Infrastructure.Persistence;

namespace Infrastructure.UseCases;

public sealed class ResourceCatalogStore(WpsmDbContext db) : IResourceCatalogStore
{
    public async Task<IReadOnlyList<Resource>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await db.Resources.AsNoTracking().OrderBy(x => x.Type).ThenBy(x => x.Name).ToListAsync(cancellationToken);

    public Task<Resource?> GetAsync(int resourceId, CancellationToken cancellationToken = default) =>
        db.Resources.FirstOrDefaultAsync(x => x.ResourceId == resourceId, cancellationToken);

    public void Add(Resource resource) => db.Resources.Add(resource);
}

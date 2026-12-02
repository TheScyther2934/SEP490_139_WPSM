using Microsoft.EntityFrameworkCore;
using Application.Persistence;
using Application.UseCases.Configuration;
using Domain.Entities;
using Infrastructure.Persistence;

namespace Infrastructure.UseCases;

/// <summary>Combos (A-21): tracked combos to change and the read model shared by the Admin and the contract form.</summary>
public sealed class PackageStore(WpsmDbContext db) : IPackageStore
{
    public Task<ServicePackage?> GetPackageAsync(int packageId, CancellationToken cancellationToken = default) =>
        db.ServicePackages.Include(x => x.Items).FirstOrDefaultAsync(x => x.PackageId == packageId, cancellationToken);

    public Task<bool> NameTakenAsync(string name, int? exceptPackageId, CancellationToken cancellationToken = default) =>
        db.ServicePackages.AnyAsync(x => x.PackageId != exceptPackageId && x.Name.ToLower() == name.ToLower(), cancellationToken);

    public async Task<IReadOnlyDictionary<int, (string Category, bool Active)>> GetServicesAsync(IReadOnlyCollection<int> catalogItemIds,
        CancellationToken cancellationToken = default) =>
        (await db.ServiceCatalogItems.AsNoTracking().Where(x => catalogItemIds.Contains(x.ItemId))
            .Select(x => new { x.ItemId, x.Category, x.Status }).ToListAsync(cancellationToken))
        .ToDictionary(x => x.ItemId, x => (x.Category, x.Status == ServiceCatalogItem.Active));

    public void Add(ServicePackage package) => db.ServicePackages.Add(package);

    public async Task<IReadOnlyList<PackageView>> GetViewsAsync(bool activeOnly, CancellationToken cancellationToken = default)
    {
        var query = db.ServicePackages.AsNoTracking();
        if (activeOnly) query = query.Where(x => x.IsActive);
        var rows = await query.OrderBy(x => x.SortOrder).ThenBy(x => x.Name)
            .Select(x => new
            {
                x.PackageId, x.Name, x.Description, x.SuggestedFromGuests, x.SortOrder, x.IsActive,
                // The order the Admin put the services in.
                Items = x.Items.OrderBy(i => i.PackageItemId)
                    .Select(i => new PackageItemView(i.CatalogItemId, i.CatalogItem.Name, i.CatalogItem.Category, i.CatalogItem.Unit, i.Quantity, i.PerTable,
                        i.CatalogItem.DefaultPrice, i.CatalogItem.Status == ServiceCatalogItem.Active)).ToList()
            }).ToListAsync(cancellationToken);
        return rows
            .Select(x => new PackageView(x.PackageId, x.Name, x.Description, x.SuggestedFromGuests, x.SortOrder, x.IsActive,
                x.Items.Where(i => !activeOnly || i.CatalogActive).Select(i => i with { Category = WpsmCategoryNames.ToDisplay(i.Category) }).ToList()))
            .Where(x => !activeOnly || x.Items.Count > 0)
            .ToList();
    }
}

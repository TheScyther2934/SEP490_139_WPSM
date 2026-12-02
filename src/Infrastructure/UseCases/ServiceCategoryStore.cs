using Microsoft.EntityFrameworkCore;
using Application.Persistence;
using Application.UseCases.Configuration;
using Domain.Entities;
using Domain.Rules;
using Infrastructure.Persistence;

namespace Infrastructure.UseCases;

/// <summary>Service categories (A-22): the table, its counts, and loading the list in force into ServiceCategories.</summary>
public sealed class ServiceCategoryStore(WpsmDbContext db) : IServiceCategoryStore
{
    public Task<ServiceCategory?> GetAsync(string code, CancellationToken cancellationToken = default) =>
        db.ServiceCategories.FirstOrDefaultAsync(x => x.Code == code, cancellationToken);

    public Task<bool> CodeTakenAsync(string code, CancellationToken cancellationToken = default) =>
        db.ServiceCategories.AnyAsync(x => x.Code.ToLower() == code.ToLower(), cancellationToken);

    public Task<bool> NameTakenAsync(string name, string? exceptCode, CancellationToken cancellationToken = default) =>
        db.ServiceCategories.AnyAsync(x => x.Code != exceptCode && x.DisplayName.ToLower() == name.ToLower(), cancellationToken);

    public Task<int> ActiveServicesAsync(string code, CancellationToken cancellationToken = default) =>
        db.ServiceCatalogItems.CountAsync(x => x.Category == code && x.Status == ServiceCatalogItem.Active, cancellationToken);

    public void Add(ServiceCategory category) => db.ServiceCategories.Add(category);

    public async Task<IReadOnlyList<ServiceCategoryView>> GetViewsAsync(bool activeOnly, CancellationToken cancellationToken = default)
    {
        var query = db.ServiceCategories.AsNoTracking();
        if (activeOnly) query = query.Where(x => x.IsActive);
        return await query.OrderBy(x => x.SortOrder).ThenBy(x => x.DisplayName)
            .Select(x => new ServiceCategoryView(x.Code, x.DisplayName, x.SortOrder, x.IsActive, x.IsSystem,
                db.ServiceCatalogItems.Count(s => s.Category == x.Code),
                db.ServiceCatalogItems.Count(s => s.Category == x.Code && s.Status == ServiceCatalogItem.Active)))
            .ToListAsync(cancellationToken);
    }

    public Task ReloadAsync(CancellationToken cancellationToken = default) => LoadAsync(db, cancellationToken);

    /// <summary>Loads the table into ServiceCategories; keeps the built-in list when the table is missing (migration not applied yet).</summary>
    public static async Task LoadAsync(WpsmDbContext db, CancellationToken cancellationToken = default)
    {
        var rows = await db.ServiceCategories.AsNoTracking().OrderBy(x => x.SortOrder)
            .Select(x => new ServiceCategories.Entry(x.Code, x.DisplayName, x.IsActive, x.SortOrder)).ToListAsync(cancellationToken);
        ServiceCategories.Use(rows);
    }
}

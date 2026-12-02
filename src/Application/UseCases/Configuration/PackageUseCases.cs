using Application.Persistence;
using Domain.Entities;
using Domain.Rules;
using Domain.Services;

namespace Application.UseCases.Configuration;

/// <summary>Data access for the combos (A-21); implemented in Infrastructure.</summary>
public interface IPackageStore
{
    /// <summary>The combo, tracked with its items.</summary>
    Task<ServicePackage?> GetPackageAsync(int packageId, CancellationToken cancellationToken = default);
    Task<bool> NameTakenAsync(string name, int? exceptPackageId, CancellationToken cancellationToken = default);
    /// <summary>Category and active flag of each requested service that exists.</summary>
    Task<IReadOnlyDictionary<int, (string Category, bool Active)>> GetServicesAsync(IReadOnlyCollection<int> catalogItemIds, CancellationToken cancellationToken = default);
    void Add(ServicePackage package);
    /// <summary>Every combo (Admin) or the active ones with their active services (Managers), by sort order.</summary>
    Task<IReadOnlyList<PackageView>> GetViewsAsync(bool activeOnly, CancellationToken cancellationToken = default);
}

/// <summary>Use case (A-21): the combos. Admins see all of them; Managers the active ones.</summary>
public sealed class ListPackages(IPackageStore store)
{
    public Task<IReadOnlyList<PackageView>> HandleAsync(bool activeOnly, CancellationToken cancellationToken = default) =>
        store.GetViewsAsync(activeOnly, cancellationToken);
}

/// <summary>
/// Use case (A-21): the Admin adds a combo (no id) or changes one. Services must exist and be active; the hall rent is never a combo line
/// (it is always added from the hall price). Contracts already signed keep their lines. Null when the combo to change is not found.
/// </summary>
public sealed class SavePackage(IPackageStore store, IUnitOfWork unitOfWork)
{
    public async Task<PackageView?> HandleAsync(int? packageId, PackageCommand command, int adminId, CancellationToken cancellationToken = default)
    {
        var (name, description, items) = PackagePolicy.Validate(command.Name, command.Description, command.SuggestedFromGuests, command.SortOrder, command.Active,
            (command.Items ?? []).Select(i => (i.CatalogItemId, i.Quantity, i.PerTable)).ToList());
        var package = packageId is { } id ? await store.GetPackageAsync(id, cancellationToken) : null;
        if (packageId is not null && package is null) return null;
        PackagePolicy.EnsureNameFree(await store.NameTakenAsync(name, packageId, cancellationToken));
        var services = await store.GetServicesAsync(items.Select(i => i.CatalogItemId).ToArray(), cancellationToken);
        foreach (var item in items)
        {
            if (!services.TryGetValue(item.CatalogItemId, out var service) || !service.Active)
                throw new BusinessRuleException("Có dịch vụ không tồn tại hoặc đã ngừng dùng trong danh mục.");
            if (service.Category == ServiceCategories.Hall)
                throw new BusinessRuleException("Không đưa dịch vụ loại Sảnh vào combo: tiền thuê sảnh luôn được tính riêng theo giá sảnh.");
        }

        var now = DateTime.UtcNow;
        if (package is null)
        {
            package = ServicePackage.Create(name, adminId, now);
            store.Add(package);
        }
        package.Change(name, description, command.SuggestedFromGuests, command.SortOrder, command.Active, items, adminId, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await store.GetViewsAsync(false, cancellationToken)).Single(p => p.PackageId == package.PackageId);
    }
}

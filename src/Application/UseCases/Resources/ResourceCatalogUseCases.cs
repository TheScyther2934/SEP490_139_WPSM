using Application.Persistence;
using Domain.Entities;
using Domain.Rules;

namespace Application.UseCases.Resources;

public sealed record ResourceCommand(string Name, string Type, int TotalQuantity);

/// <summary>Data access for the Resource catalog use cases (RESOURCE-STATUS, outside the SRS); implemented in Infrastructure.</summary>
public interface IResourceCatalogStore
{
    Task<IReadOnlyList<Resource>> GetAllAsync(CancellationToken cancellationToken = default);
    /// <summary>Tracked, for editing or changing its status.</summary>
    Task<Resource?> GetAsync(int resourceId, CancellationToken cancellationToken = default);
    void Add(Resource resource);
}

internal static class ResourceCatalogViews
{
    public static ResourceView View(Resource x) => new(x.ResourceId, x.Name, x.Type, x.TotalQuantity, x.Status, x.StatusNote);
}

/// <summary>Use case (Admin screen "Quản lý tài nguyên"): adds a type of shared equipment, Active by default.</summary>
public sealed class AddResource(IResourceCatalogStore store, IUnitOfWork unitOfWork)
{
    public async Task<ResourceView> HandleAsync(ResourceCommand command, CancellationToken cancellationToken = default)
    {
        var (name, type, quantity) = ResourceAllocationPolicy.ValidateCatalog(command.Name, command.Type, command.TotalQuantity);
        var resource = Resource.Create(name, type, quantity);
        store.Add(resource);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ResourceCatalogViews.View(resource);
    }
}

/// <summary>Use case: the Admin edits name, type or total quantity; the status stays (changed separately).</summary>
public sealed class UpdateResource(IResourceCatalogStore store, IUnitOfWork unitOfWork)
{
    public async Task<ResourceView?> HandleAsync(int resourceId, ResourceCommand command, CancellationToken cancellationToken = default)
    {
        var resource = await store.GetAsync(resourceId, cancellationToken);
        if (resource is null) return null;
        var (name, type, quantity) = ResourceAllocationPolicy.ValidateCatalog(command.Name, command.Type, command.TotalQuantity);
        resource.Edit(name, type, quantity);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ResourceCatalogViews.View(resource);
    }
}

/// <summary>Use case (Admin screen): sets any of the three statuses, with an optional note.</summary>
public sealed class SetResourceStatus(IResourceCatalogStore store, IUnitOfWork unitOfWork)
{
    public async Task<ResourceView?> HandleAsync(int resourceId, string status, string? note, CancellationToken cancellationToken = default)
    {
        var resource = await store.GetAsync(resourceId, cancellationToken);
        if (resource is null) return null;
        ResourceAllocationPolicy.EnsureValidStatus(status);
        resource.SetStatus(status, note);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ResourceCatalogViews.View(resource);
    }
}

/// <summary>
/// Use case (M-21, Manager's resource calendar): reports equipment broken during an event, or clears it once fixed.
/// Unlike SetResourceStatus, the Manager only ever moves between Active and Maintenance; Retired stays an Admin decision.
/// </summary>
public sealed class ReportResourceIssue(IResourceCatalogStore store, IUnitOfWork unitOfWork)
{
    public async Task<ResourceView?> HandleAsync(int resourceId, bool broken, string? note, CancellationToken cancellationToken = default)
    {
        var resource = await store.GetAsync(resourceId, cancellationToken);
        if (resource is null) return null;
        resource.SetStatus(broken ? Resource.Maintenance : Resource.Active, note);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ResourceCatalogViews.View(resource);
    }
}

namespace Domain.Entities;

public partial class ServicePackage
{
    /// <summary>A new combo; values already checked (PackagePolicy.Validate). Items are set with <see cref="Change"/>.</summary>
    public static ServicePackage Create(string name, int updatedBy, DateTime nowUtc) => new()
    {
        Name = name, IsActive = true, UpdatedBy = updatedBy, UpdatedAt = nowUtc
    };

    /// <summary>
    /// Replaces the details and the list of services, keeping the order given. Events already signed copied their lines at signing,
    /// so changing a combo never changes a contract.
    /// </summary>
    public void Change(string name, string? description, int suggestedFromGuests, int sortOrder, bool active,
        IReadOnlyList<(int CatalogItemId, int Quantity, bool PerTable)> items, int updatedBy, DateTime nowUtc)
    {
        Name = name;
        Description = description;
        SuggestedFromGuests = suggestedFromGuests;
        SortOrder = sortOrder;
        IsActive = active;
        // The lines are rebuilt so their keys follow the order given (nothing refers to a combo line, contracts copy them).
        Items.Clear();
        foreach (var (catalogItemId, quantity, perTable) in items)
            Items.Add(new ServicePackageItem { CatalogItemId = catalogItemId, Quantity = quantity, PerTable = perTable });
        UpdatedBy = updatedBy;
        UpdatedAt = nowUtc;
    }
}

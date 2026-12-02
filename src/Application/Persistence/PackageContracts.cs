namespace Application.Persistence;

// Service combos (A-21, outside the SRS): shared by every hall. UnitPrice is always the current default price of the service.

/// <summary>A combo line: Quantity is per table when PerTable. CatalogActive false: the service was turned off (left out of new contracts).</summary>
public sealed record PackageItemView(int CatalogItemId, string Name, string Category, string Unit, int Quantity, bool PerTable, decimal UnitPrice, bool CatalogActive = true);

/// <summary>A combo. Managers only get the active ones, with their active services.</summary>
public sealed record PackageView(int PackageId, string Name, string? Description, int SuggestedFromGuests, int SortOrder, bool Active,
    IReadOnlyList<PackageItemView> Items);

public sealed record PackageItemCommand(int CatalogItemId, int Quantity, bool PerTable);
public sealed record PackageCommand(string? Name, string? Description, int SuggestedFromGuests, int SortOrder, bool Active, IReadOnlyList<PackageItemCommand> Items);

// Service categories (A-22).

/// <summary>A category; Services counts the services in it, ActiveServices those still offered (they block turning it off).</summary>
public sealed record ServiceCategoryView(string Code, string Name, int SortOrder, bool Active, bool IsSystem, int Services = 0, int ActiveServices = 0);

public sealed record ServiceCategoryCommand(string? Code, string? Name, int SortOrder, bool Active);

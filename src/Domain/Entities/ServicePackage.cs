namespace Domain.Entities;

/// <summary>
/// A service combo (A-21), offered in every hall. The Manager picks one per contract and may drop or add services. The combo keeps no
/// price of its own: each line is priced at the current default price of its service. SuggestedFromGuests: the combo is suggested
/// for halls holding at least that many guests (the largest threshold a hall reaches wins), so bigger halls get higher combos.
/// </summary>
public partial class ServicePackage
{
    public int PackageId { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public int SuggestedFromGuests { get; set; }

    public int SortOrder { get; set; }

    /// <summary>Off: not offered for new contracts; events signed with it keep their lines.</summary>
    public bool IsActive { get; set; }

    public int UpdatedBy { get; set; }

    public DateTime UpdatedAt { get; set; }

    public virtual ICollection<ServicePackageItem> Items { get; set; } = new List<ServicePackageItem>();
}

/// <summary>A service included in a combo: a fixed quantity, or Quantity per table when PerTable (e.g. 10 chairs per table).</summary>
public partial class ServicePackageItem
{
    public int PackageItemId { get; set; }

    public int PackageId { get; set; }

    public int CatalogItemId { get; set; }

    public int Quantity { get; set; }

    public bool PerTable { get; set; }

    public virtual ServicePackage Package { get; set; } = null!;

    public virtual ServiceCatalogItem CatalogItem { get; set; } = null!;
}

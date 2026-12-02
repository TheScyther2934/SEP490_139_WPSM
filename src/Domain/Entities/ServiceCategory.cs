namespace Domain.Entities;

/// <summary>
/// A category of the service catalog (A-22). Code is stored on ServiceCatalogItems.Category (English, L-10); DisplayName is shown.
/// System categories (Hall) are created by the migration and cannot be renamed or turned off.
/// </summary>
public partial class ServiceCategory
{
    public string Code { get; set; } = null!;

    public string DisplayName { get; set; } = null!;

    public int SortOrder { get; set; }

    public bool IsActive { get; set; }

    public bool IsSystem { get; set; }

    public static ServiceCategory Create(string code, string displayName, int sortOrder) => new()
    {
        Code = code, DisplayName = displayName, SortOrder = sortOrder, IsActive = true
    };

    public void Change(string displayName, int sortOrder, bool active)
    {
        DisplayName = displayName;
        SortOrder = sortOrder;
        IsActive = active;
    }
}

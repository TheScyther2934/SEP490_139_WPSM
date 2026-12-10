namespace Domain.Entities;

/// <summary>Danh mục nhà cung cấp dịch vụ (hoa, in ấn, âm thanh...), dùng lại giữa nhiều sự kiện.</summary>
public partial class Supplier
{
    public int SupplierId { get; set; }
    public string Name { get; set; } = null!;
    public string? Phone { get; set; }
    public string ServiceType { get; set; } = null!;
    public string Status { get; set; } = "Active";
    public int CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;
    public virtual ICollection<SupplierPayment> Payments { get; set; } = new List<SupplierPayment>();
    public virtual ICollection<ServiceCatalogItem> CatalogItems { get; set; } = new List<ServiceCatalogItem>();
}

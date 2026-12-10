namespace Domain.Entities;

/// <summary>
/// Chi phí trả cho nhà cung cấp của một dòng dịch vụ (SpecItem hoặc AddonContractItem - đúng một trong hai).
/// Vòng đời Due -> Paid giống Payment: chuyển khoản bắt buộc có biên nhận, tiền mặt thì không.
/// </summary>
public partial class SupplierPayment
{
    public int SupplierPaymentId { get; set; }
    public int ProjectId { get; set; }
    public int SupplierId { get; set; }
    public int? SpecItemId { get; set; }
    public int? AddonItemId { get; set; }
    public string Description { get; set; } = null!;
    public decimal Amount { get; set; }
    public string Status { get; set; } = "Due";
    public string? PaymentMethod { get; set; }
    public string? ReceiptFilePath { get; set; }
    public string? ReceiptFileName { get; set; }
    public string? ReceiptContentType { get; set; }
    public DateOnly? PaidDate { get; set; }
    public int CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public int? RecordedBy { get; set; }

    public virtual WeddingProject Project { get; set; } = null!;
    public virtual Supplier Supplier { get; set; } = null!;
    public virtual SpecItem? SpecItem { get; set; }
    public virtual AddonContractItem? AddonItem { get; set; }
    public virtual User CreatedByNavigation { get; set; } = null!;
    public virtual User? RecordedByNavigation { get; set; }
}

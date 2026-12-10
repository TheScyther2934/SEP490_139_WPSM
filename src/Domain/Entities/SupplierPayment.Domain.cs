using Domain.Rules;

namespace Domain.Entities;

public partial class SupplierPayment
{
    /// <summary>Manager ghi nhận một khoản cần trả nhà cung cấp (Due), chưa chi.</summary>
    public static SupplierPayment CreateDue(int projectId, int supplierId, int? specItemId, int? addonItemId, string description,
        decimal amount, int createdBy, DateTime now)
    {
        SupplierPolicy.ValidateLine(specItemId, addonItemId);
        var (validDescription, validAmount) = SupplierPolicy.ValidateAmount(description, amount);
        return new SupplierPayment
        {
            ProjectId = projectId, SupplierId = supplierId, SpecItemId = specItemId, AddonItemId = addonItemId,
            Description = validDescription, Amount = validAmount, Status = "Due", CreatedBy = createdBy, CreatedAt = now
        };
    }

    /// <summary>Kế toán/Admin ghi nhận đã chi tiền mặt: không cần biên nhận.</summary>
    public void PayCash(int recordedBy, DateOnly paidDate)
    {
        if (Status == "Paid") throw new BusinessRuleException("Khoản chi cho nhà cung cấp đã được ghi nhận.");
        Status = "Paid";
        PaymentMethod = EventBookingPolicy.Cash;
        RecordedBy = recordedBy;
        PaidDate = paidDate;
    }

    /// <summary>Kế toán/Admin ghi nhận đã chi qua chuyển khoản: bắt buộc có biên nhận.</summary>
    public void PayBank(string storageKey, string fileName, string contentType, int recordedBy, DateOnly paidDate)
    {
        if (Status == "Paid") throw new BusinessRuleException("Khoản chi cho nhà cung cấp đã được ghi nhận.");
        Status = "Paid";
        PaymentMethod = EventBookingPolicy.Bank;
        ReceiptFilePath = storageKey;
        ReceiptFileName = fileName;
        ReceiptContentType = contentType;
        RecordedBy = recordedBy;
        PaidDate = paidDate;
    }
}

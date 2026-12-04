using Domain.Rules;
using Domain.Services;

namespace Domain.Entities;

/// <summary>A deposit already paid when the event is created (accountant flow): how, by whom, when, and the receipt file if any.</summary>
public sealed record PaidDeposit(string Method, int RecordedBy, DateOnly PaidDate, string? ReceiptKey = null, string? ReceiptName = null, string? ReceiptContentType = null);

public partial class WeddingProject
{
    /// <summary>
    /// Stage 1 (UC-03): the signed event with its services, the creator as Primary operator and the deposit.
    /// Paid on the spot in cash, or due until the Manager records the bank receipt.
    /// Lines and deposit must already be checked with <see cref="EventBookingPolicy"/>.
    /// </summary>
    public static WeddingProject Book(string projectCode, User customer, int managerId, int hallId, int slotId, DateOnly eventDate,
        IReadOnlyList<(BookingLine Line, string Description)> lines, decimal deposit, string paymentMethod, DateTime nowUtc, DateOnly todayVn,
        EventTerms? terms = null, int? packageId = null, int? tableCount = null, int? createdBy = null, PaidDeposit? paid = null)
    {
        var contractValue = EventBookingPolicy.ContractValue(lines.Select(x => x.Line).ToList());
        var project = new WeddingProject
        {
            ProjectCode = projectCode,
            Customer = customer,
            ManagerId = managerId,
            // The accountant who took the deposit when created from a contract draft; the Manager in the older flow.
            CreatedBy = createdBy ?? managerId,
            HallId = hallId,
            SlotId = slotId,
            EventDate = eventDate,
            BaseContractValue = contractValue,
            DepositAmount = deposit,
            // Signed in stage 1, adjustable in stage 2 until the lock date; CurrentTotal follows the service lines.
            CurrentTotal = contractValue,
            Status = EventStatus.Adjusting,
            CreatedAt = nowUtc,
            // The policy in force at signing; later policy versions do not change this event.
            Terms = terms,
            PackageId = packageId,
            TableCount = tableCount
        };
        // The creator is the Primary operator; co-managers are added later from M-04 or by an Admin.
        project.ProjectManagers.Add(new ProjectManager { ManagerId = managerId, Role = "Primary", AssignedBy = createdBy ?? managerId, AssignedAt = nowUtc,
            Reason = createdBy is null ? "Người tạo sự kiện" : "Kế toán giao khi nhận cọc" });
        foreach (var (line, description) in lines)
            project.SpecItems.Add(new SpecItem { CatalogItemId = line.CatalogItemId, Description = description, Quantity = line.Quantity, UnitPrice = line.UnitPrice });

        if (paid is not null)
        {
            project.Payments.Add(new Payment
            {
                PaymentType = "Deposit",
                Status = "Paid",
                DueDate = paid.PaidDate,
                Amount = deposit,
                PaymentMethod = paid.Method,
                PaidDate = paid.PaidDate,
                RecordedBy = paid.RecordedBy,
                ReceiptFilePath = paid.ReceiptKey,
                ReceiptFileName = paid.ReceiptName,
                ReceiptContentType = paid.ReceiptContentType
            });
            return project;
        }
        var paidInCash = paymentMethod == EventBookingPolicy.Cash;
        project.Payments.Add(new Payment
        {
            PaymentType = "Deposit",
            Status = paidInCash ? "Paid" : "Due",
            DueDate = todayVn,
            Amount = deposit,
            PaymentMethod = paidInCash ? EventBookingPolicy.Cash : null,
            PaidDate = paidInCash ? todayVn : null,
            RecordedBy = paidInCash ? managerId : null
        });
        return project;
    }
}

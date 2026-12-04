using Domain.Rules;

namespace Domain.Entities;

/// <summary>
/// A contract prepared by the accountant before the deposit is paid. It is not an event yet: the event (WeddingProjects) and the customer
/// only exists once the deposit request is paid. Issued, it holds its hall slot until <see cref="HoldUntil"/>: the end of the day when the
/// customer pays at the counter, the policy's DepositTransferDays when the customer transfers from home (then the customer account is
/// created at issue so the customer can see the request and pay). The form is kept as JSON (<see cref="Payload"/>); the columns beside it
/// are what lists, the slot hold and the deposit need.
/// </summary>
public partial class ContractDraft
{
    public int ContractDraftId { get; set; }
    public string Status { get; set; } = ContractDraftStatus.Draft;
    /// <summary>The CreateProjectCommand as JSON.</summary>
    public string Payload { get; set; } = null!;
    public string CoupleName { get; set; } = null!;
    public string CustomerEmail { get; set; } = null!;
    public string? CustomerPhone { get; set; }
    public int HallId { get; set; }
    public int SlotId { get; set; }
    public DateOnly EventDate { get; set; }
    public decimal ContractValue { get; set; }
    public decimal DepositAmount { get; set; }
    /// <summary>The Manager who will operate the event once the deposit is paid (acceptance comes with step 5).</summary>
    public int ManagerId { get; set; }
    public string? Note { get; set; }

    public int CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public int? UpdatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public int? IssuedBy { get; set; }
    public DateTime? IssuedAt { get; set; }
    /// <summary>Vietnam day of issuing: prices, price frames and the policy are taken as of this day when the deposit is paid.</summary>
    public DateOnly? PriceDay { get; set; }
    public DateTime? HoldUntil { get; set; }
    /// <summary>How the customer pays the deposit (<see cref="DepositOptions"/>); chosen at issue, changeable until the money arrives.</summary>
    public string? PaymentOption { get; set; }
    /// <summary>The policy's DepositTransferDays copied at issue: a later change of option counts the hold from the issue time with it.</summary>
    public int? TransferDays { get; set; }
    /// <summary>Customer account created before the deposit (transfer from home); the event is then created for this account.</summary>
    public int? CustomerUserId { get; set; }
    /// <summary>When the customer was reminded that the transfer deadline is near (once).</summary>
    public DateTime? TransferRemindedAt { get; set; }

    public int? ProjectId { get; set; }
    public DateTime? ConvertedAt { get; set; }

    public int? CancelledBy { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }

    public uint RowVersion { get; set; }

    public virtual Hall Hall { get; set; } = null!;
    public virtual Slot Slot { get; set; } = null!;
    public virtual User Manager { get; set; } = null!;
    public virtual User? Customer { get; set; }
    public virtual WeddingProject? Project { get; set; }
}

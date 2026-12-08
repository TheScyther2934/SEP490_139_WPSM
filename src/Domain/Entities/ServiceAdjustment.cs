using System.Text.Json;
using Domain.Rules;

namespace Domain.Entities;

/// <summary>
/// A stage-2 adjustment proposed by the operator ("Đề xuất điều chỉnh"): the full list of service lines the event would have. Applied only
/// when the customer confirms it; refused by the customer, withdrawn or replaced by the operator, or expired on the lock date otherwise.
/// One pending proposal per event at most.
/// </summary>
public partial class ServiceAdjustment
{
    public int ServiceAdjustmentId { get; set; }
    public int ProjectId { get; set; }
    public string Status { get; set; } = ServiceAdjustmentStatus.Pending;
    /// <summary>JSON array of <see cref="ProposedLine"/>: every line of the event after the change.</summary>
    public string Lines { get; set; } = "[]";
    public string NoteType { get; set; } = null!;
    public string Note { get; set; } = null!;
    public decimal TotalBefore { get; set; }
    public decimal TotalAfter { get; set; }
    public int ProposedBy { get; set; }
    public DateTime ProposedAt { get; set; }
    /// <summary>The lock date: a proposal not answered by then expires.</summary>
    public DateOnly ExpiresOn { get; set; }
    public int? RespondedBy { get; set; }
    public DateTime? RespondedAt { get; set; }
    /// <summary>Why it was refused, withdrawn or expired.</summary>
    public string? ResponseNote { get; set; }
    public uint RowVersion { get; set; }

    public virtual WeddingProject Project { get; set; } = null!;
}

/// <summary>One proposed service line, with the service name copied so the proposal reads the same later.</summary>
public sealed record ProposedLine(int CatalogItemId, string Name, string Description, int Quantity, decimal UnitPrice)
{
    public decimal LineTotal => Quantity * UnitPrice;
}

public partial class ServiceAdjustment
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static ServiceAdjustment Propose(int projectId, IReadOnlyList<ProposedLine> lines, string noteType, string note, decimal totalBefore, int proposedBy,
        DateTime nowUtc, DateOnly expiresOn) => new()
    {
        ProjectId = projectId, Lines = JsonSerializer.Serialize(lines, Json), NoteType = noteType, Note = note, TotalBefore = totalBefore,
        TotalAfter = lines.Sum(l => l.LineTotal), ProposedBy = proposedBy, ProposedAt = nowUtc, ExpiresOn = expiresOn, Status = ServiceAdjustmentStatus.Pending
    };

    public IReadOnlyList<ProposedLine> ReadLines() => JsonSerializer.Deserialize<List<ProposedLine>>(Lines, Json) ?? [];

    public IReadOnlyList<AdjustedLine> ToAdjustedLines() =>
        ReadLines().Select(l => new AdjustedLine(l.CatalogItemId, l.Description, l.Quantity, l.UnitPrice)).ToList();

    public void Confirm(int customerId, DateTime nowUtc) => Close(ServiceAdjustmentStatus.Confirmed, customerId, nowUtc, null);

    public void Reject(int customerId, string reason, DateTime nowUtc) => Close(ServiceAdjustmentStatus.Rejected, customerId, nowUtc, reason);

    public void Withdraw(int operatorId, string reason, DateTime nowUtc) => Close(ServiceAdjustmentStatus.Withdrawn, operatorId, nowUtc, reason);

    /// <summary>The lock date came before the customer answered (set by the lock job, or found expired when the customer answers).</summary>
    public void Expire(DateTime nowUtc) => Close(ServiceAdjustmentStatus.Expired, null, nowUtc, "Hết hiệu lực ở ngày khóa dịch vụ, khách chưa xác nhận.");

    private void Close(string status, int? by, DateTime nowUtc, string? note)
    {
        ServiceAdjustmentPolicy.EnsurePending(Status);
        Status = status;
        RespondedBy = by;
        RespondedAt = nowUtc;
        ResponseNote = note;
    }
}

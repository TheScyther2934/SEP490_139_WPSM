using Domain.Rules;

namespace Domain.Entities;

/// <summary>
/// A request to a Manager to take an event ("Giao quản lý"): from the Accountant (Assignment) or from the Manager in charge (Handover).
/// Answered within 24 hours; one pending request per event. Kept as the history of who operated the event and why.
/// </summary>
public partial class ManagerAssignment
{
    public int ManagerAssignmentId { get; set; }
    public int ProjectId { get; set; }
    public string Kind { get; set; } = null!;
    /// <summary>The Manager asked to take the event.</summary>
    public int ManagerId { get; set; }
    /// <summary>Handover: the Manager in charge who hands it over.</summary>
    public int? FromManagerId { get; set; }
    public string Status { get; set; } = ManagerAssignmentStatus.Pending;
    public int RequestedBy { get; set; }
    public DateTime RequestedAt { get; set; }
    public DateTime DueAt { get; set; }
    public string? Note { get; set; }
    public DateTime? RespondedAt { get; set; }
    /// <summary>Why it was refused, cancelled or expired.</summary>
    public string? ResponseNote { get; set; }
    public uint RowVersion { get; set; }

    public virtual WeddingProject Project { get; set; } = null!;
}

public partial class ManagerAssignment
{
    public static ManagerAssignment Request(int projectId, string kind, int managerId, int? fromManagerId, int requestedBy, string? note, DateTime nowUtc) => new()
    {
        ProjectId = projectId, Kind = kind, ManagerId = managerId, FromManagerId = fromManagerId, RequestedBy = requestedBy, Note = note,
        RequestedAt = nowUtc, DueAt = nowUtc + ManagerAssignmentPolicy.AnswerWithin, Status = ManagerAssignmentStatus.Pending
    };

    public void Accept(DateTime nowUtc) => Close(ManagerAssignmentStatus.Accepted, nowUtc, null);
    public void Refuse(string reason, DateTime nowUtc) => Close(ManagerAssignmentStatus.Refused, nowUtc, reason);
    public void Expire(DateTime nowUtc) => Close(ManagerAssignmentStatus.Expired, nowUtc, "Quá 24 giờ chưa nhận.");
    public void Cancel(string reason, DateTime nowUtc) => Close(ManagerAssignmentStatus.Cancelled, nowUtc, reason);

    private void Close(string status, DateTime nowUtc, string? note)
    {
        ManagerAssignmentPolicy.EnsurePending(Status);
        Status = status;
        RespondedAt = nowUtc;
        ResponseNote = note;
    }
}

public partial class WeddingProject
{
    /// <summary>
    /// Another Manager is in charge from now (assigned again by the Accountant, or a handover accepted): ManagerId moves and the Primary
    /// operator row follows (the old one is kept as history). Needs ProjectManagers loaded.
    /// </summary>
    public void ChangeManagerInCharge(int newManagerId, int actorId, string reason, DateTime nowUtc)
    {
        // CK_ProjectManagers_PrimaryKept: a Primary row is never closed, so the old one becomes a closed CoManager row (reason says why).
        foreach (var row in ProjectManagers.Where(x => x.Role == CoOperatorPolicy.Primary && x.RemovedAt is null))
        {
            row.Role = CoOperatorPolicy.CoManager;
            row.RemovedAt = nowUtc;
            row.RemovedBy = actorId;
            row.RemovalReason = reason.Length > 500 ? reason[..500] : reason;
        }
        // The new Manager may have been a co-operator: that row ends, they are the Primary now.
        foreach (var row in ProjectManagers.Where(x => x.ManagerId == newManagerId && x.RemovedAt is null))
        {
            row.RemovedAt = nowUtc;
            row.RemovedBy = actorId;
            row.RemovalReason = "Trở thành quản lý phụ trách";
        }
        ManagerId = newManagerId;
        ProjectManagers.Add(new ProjectManager { ManagerId = newManagerId, Role = CoOperatorPolicy.Primary, AssignedBy = actorId, AssignedAt = nowUtc,
            Reason = reason.Length > 500 ? reason[..500] : reason });
    }
}

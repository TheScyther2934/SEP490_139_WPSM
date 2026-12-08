namespace Application.Persistence;

public sealed record ManagerAssignmentView(int Id, string Kind, string Status, int ManagerId, string ManagerName, string? FromManagerName, string RequestedByName,
    DateTime RequestedAt, DateTime DueAt, string? Note, DateTime? RespondedAt, string? ResponseNote);

/// <summary>
/// Who is in charge of an event and whether they accepted it, the pending request and the history. The flags say what the reader may do:
/// accept/refuse a request made to them, hand over (Manager in charge), withdraw their handover, give it to someone else (Accountant).
/// </summary>
public sealed record EventAssignmentView(string ProjectCode, int ManagerId, string ManagerName, bool Accepted, DateTime? AwaitingSince, ManagerAssignmentView? Pending,
    IReadOnlyList<ManagerAssignmentView> History, bool CanAnswer, bool CanHandOver, bool CanCancelHandover, bool CanReassign, bool IsCoOperator);

/// <summary>An event without an accepted Manager, in the Accountant's list.</summary>
public sealed record AwaitingManagerRow(string ProjectCode, string CustomerName, DateOnly EventDate, string HallName, string Status, int ManagerId, string ManagerName,
    DateTime AwaitingSince, string State, DateTime? DueAt, string? LastNote);

/// <summary>A request waiting for this Manager (assignment or handover).</summary>
public sealed record MyAssignmentRow(string ProjectCode, string CustomerName, DateOnly EventDate, string HallName, string Kind, string? FromManagerName, DateTime DueAt, string? Note);

public interface IManagerAssignmentReads
{
    /// <summary>Scoped: a Manager operating, watching or asked to take the event; office every event. Null when not found for this user.</summary>
    Task<EventAssignmentView?> GetForEventAsync(string projectCode, int userId, string role, CancellationToken cancellationToken = default);
    /// <summary>Events nobody accepted yet (waiting, refused, expired), oldest first.</summary>
    Task<IReadOnlyList<AwaitingManagerRow>> ListAwaitingAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MyAssignmentRow>> ListMinePendingAsync(int managerId, CancellationToken cancellationToken = default);
}

/// <summary>Whether a Manager may change an event: only the Manager in charge who accepted it (co-operators only watch).</summary>
public interface IOperatorGate
{
    /// <summary>Null when the event does not exist (the endpoint answers); otherwise the refusal message, or empty when allowed.</summary>
    Task<string?> RefusalAsync(string projectCode, int managerId, CancellationToken cancellationToken = default);
}

using Domain.Entities;
using Domain.Rules;

namespace Application.UseCases.Assignments;

/// <summary>Data access of the Manager assignments; implemented in Infrastructure. Entities come back tracked.</summary>
public interface IManagerAssignmentStore
{
    /// <summary>The event with its operator rows; null when not found.</summary>
    Task<WeddingProject?> GetEventAsync(string projectCode, CancellationToken cancellationToken = default);
    Task<ManagerAssignment?> GetPendingAsync(int projectId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ManagerAssignment>> GetOverdueAsync(DateTime nowUtc, CancellationToken cancellationToken = default);
    Task<bool> IsActiveManagerAsync(int userId, CancellationToken cancellationToken = default);
    Task<string> GetUserNameAsync(int userId, CancellationToken cancellationToken = default);
    void Add(ManagerAssignment assignment);
}

/// <summary>Who hears about an assignment (staged, saved by the use case).</summary>
public interface IManagerAssignmentMessages
{
    /// <summary>The Manager asked to take the event (assignment or handover), with the 24-hour deadline.</summary>
    Task RequestedAsync(ManagerAssignment request, string projectCode, string? fromName, CancellationToken cancellationToken = default);
    /// <summary>Accepted: the Accountants (and, for a handover, the Manager who handed it over).</summary>
    Task AcceptedAsync(ManagerAssignment request, string projectCode, string managerName, CancellationToken cancellationToken = default);
    /// <summary>Refused or expired: the Accountants choose another Manager; for a handover the Manager who asked keeps the event.</summary>
    Task NotTakenAsync(ManagerAssignment request, string projectCode, string managerName, CancellationToken cancellationToken = default);
    /// <summary>The Manager whose pending request was replaced or withdrawn.</summary>
    Task CancelledAsync(ManagerAssignment request, string projectCode, CancellationToken cancellationToken = default);
}

internal static class AssignmentSteps
{
    /// <summary>The pending request for this user, or a clear refusal. An overdue one is expired (and saved by the caller) instead.</summary>
    public static ManagerAssignment EnsureMine(ManagerAssignment? pending, int userId, DateTime nowUtc)
    {
        if (pending is null || pending.ManagerId != userId) throw new BusinessRuleException("Không có yêu cầu nào đang chờ bạn nhận ở sự kiện này.");
        return pending;
    }
}

/// <summary>
/// Use case (Manager): accept the event within 24 hours. An assignment makes them operate it from now; a handover moves the event to them
/// (the Manager who handed it over loses access, the history stays). The Accountants are told.
/// </summary>
public sealed class AcceptManagerAssignment(IManagerAssignmentStore store, IManagerAssignmentMessages messages, IUnitOfWork unitOfWork)
{
    public async Task<bool> HandleAsync(string projectCode, int managerId, CancellationToken cancellationToken = default)
    {
        var project = await store.GetEventAsync(projectCode, cancellationToken);
        if (project is null) return false;
        var now = DateTime.UtcNow;
        var request = AssignmentSteps.EnsureMine(await store.GetPendingAsync(project.ProjectId, cancellationToken), managerId, now);
        var name = await store.GetUserNameAsync(managerId, cancellationToken);
        if (ManagerAssignmentPolicy.IsOverdue(request.DueAt, now))
        {
            request.Expire(now);
            await messages.NotTakenAsync(request, project.ProjectCode, name, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            throw new BusinessRuleException("Yêu cầu đã quá hạn 24 giờ. Kế toán sẽ giao lại cho bạn hoặc người khác.");
        }
        request.Accept(now);
        if (request.Kind == ManagerAssignmentKinds.Handover)
            project.ChangeManagerInCharge(managerId, managerId, $"Nhận chuyển giao từ {await store.GetUserNameAsync(request.FromManagerId!.Value, cancellationToken)}", now);
        project.AwaitingManagerSince = null;
        await messages.AcceptedAsync(request, project.ProjectCode, name, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

/// <summary>Use case (Manager): refuse with a reason. An assignment goes back to the Accountants; a handover leaves the event with its Manager.</summary>
public sealed class RefuseManagerAssignment(IManagerAssignmentStore store, IManagerAssignmentMessages messages, IUnitOfWork unitOfWork)
{
    public async Task<bool> HandleAsync(string projectCode, int managerId, string? reason, CancellationToken cancellationToken = default)
    {
        var project = await store.GetEventAsync(projectCode, cancellationToken);
        if (project is null) return false;
        var now = DateTime.UtcNow;
        var request = AssignmentSteps.EnsureMine(await store.GetPendingAsync(project.ProjectId, cancellationToken), managerId, now);
        request.Refuse(ManagerAssignmentPolicy.EnsureReason(reason, "lý do từ chối"), now);
        await messages.NotTakenAsync(request, project.ProjectCode, await store.GetUserNameAsync(managerId, cancellationToken), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

/// <summary>
/// Use case (Accountant): give the event to another Manager while nobody accepted it (waiting, refused or expired). The pending request, if
/// any, is cancelled; the new Manager has 24 hours.
/// </summary>
public sealed class ReassignManager(IManagerAssignmentStore store, IManagerAssignmentMessages messages, IUnitOfWork unitOfWork)
{
    public async Task<bool> HandleAsync(string projectCode, int newManagerId, string? note, int accountantId, CancellationToken cancellationToken = default)
    {
        var project = await store.GetEventAsync(projectCode, cancellationToken);
        if (project is null) return false;
        ManagerAssignmentPolicy.EnsureCanReassign(project.AwaitingManagerSince, project.Status);
        if (!await store.IsActiveManagerAsync(newManagerId, cancellationToken)) throw new BusinessRuleException("Chọn một quản lý đang hoạt động.");
        var now = DateTime.UtcNow;
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        // One pending request per event (UX_ManagerAssignments_Pending): the old one is closed and saved first.
        if (await store.GetPendingAsync(project.ProjectId, cancellationToken) is { } pending)
        {
            if (pending.ManagerId == newManagerId) throw new BusinessRuleException("Quản lý này đang được chờ nhận sự kiện.");
            pending.Cancel("Kế toán giao cho người khác.", now);
            await messages.CancelledAsync(pending, project.ProjectCode, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        var text = note?.Trim() is { Length: > 0 } n ? n[..Math.Min(n.Length, 500)] : null;
        if (project.ManagerId != newManagerId) project.ChangeManagerInCharge(newManagerId, accountantId, text ?? "Kế toán giao lại", now);
        project.AwaitingManagerSince = now;
        var request = ManagerAssignment.Request(project.ProjectId, ManagerAssignmentKinds.Assignment, newManagerId, null, accountantId, text, now);
        store.Add(request);
        await messages.RequestedAsync(request, project.ProjectCode, null, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}

/// <summary>
/// Use case (Manager in charge): hand the event over to another Manager, with a reason. They stay in charge until the other one accepts
/// (24 hours); the Accountants are told when it is accepted. A pending handover can be withdrawn.
/// </summary>
public sealed class RequestHandover(IManagerAssignmentStore store, IManagerAssignmentMessages messages, IUnitOfWork unitOfWork)
{
    public async Task<bool> HandleAsync(string projectCode, int managerId, int toManagerId, string? reason, CancellationToken cancellationToken = default)
    {
        var project = await store.GetEventAsync(projectCode, cancellationToken);
        if (project is null) return false;
        ManagerAssignmentPolicy.EnsureCanHandOver(project.ManagerId, project.AwaitingManagerSince, managerId, toManagerId, project.Status);
        if (!await store.IsActiveManagerAsync(toManagerId, cancellationToken)) throw new BusinessRuleException("Chọn một quản lý đang hoạt động.");
        if (await store.GetPendingAsync(project.ProjectId, cancellationToken) is not null)
            throw new BusinessRuleException("Đang có một yêu cầu chuyển giao chờ nhận. Rút lại yêu cầu đó trước.");
        var text = ManagerAssignmentPolicy.EnsureReason(reason, "lý do chuyển giao");
        var request = ManagerAssignment.Request(project.ProjectId, ManagerAssignmentKinds.Handover, toManagerId, managerId, managerId, text, DateTime.UtcNow);
        store.Add(request);
        await messages.RequestedAsync(request, project.ProjectCode, await store.GetUserNameAsync(managerId, cancellationToken), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

/// <summary>Use case (Manager in charge): withdraw the handover not accepted yet.</summary>
public sealed class CancelHandover(IManagerAssignmentStore store, IManagerAssignmentMessages messages, IUnitOfWork unitOfWork)
{
    public async Task<bool> HandleAsync(string projectCode, int managerId, CancellationToken cancellationToken = default)
    {
        var project = await store.GetEventAsync(projectCode, cancellationToken);
        if (project is null) return false;
        var pending = await store.GetPendingAsync(project.ProjectId, cancellationToken);
        if (pending is not { Kind: ManagerAssignmentKinds.Handover } || pending.FromManagerId != managerId)
            throw new BusinessRuleException("Không có yêu cầu chuyển giao nào của bạn đang chờ.");
        pending.Cancel("Người chuyển giao rút lại.", DateTime.UtcNow);
        await messages.CancelledAsync(pending, project.ProjectCode, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

/// <summary>Use case (hourly job): requests not answered within 24 hours expire; the Accountants (or the Manager handing over) are told.</summary>
public sealed class ExpireManagerAssignments(IManagerAssignmentStore store, IManagerAssignmentMessages messages, IUnitOfWork unitOfWork)
{
    public async Task<int> HandleAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var overdue = await store.GetOverdueAsync(now, cancellationToken);
        foreach (var request in overdue)
        {
            request.Expire(now);
            await messages.NotTakenAsync(request, request.Project.ProjectCode, await store.GetUserNameAsync(request.ManagerId, cancellationToken), cancellationToken);
        }
        if (overdue.Count > 0) await unitOfWork.SaveChangesAsync(cancellationToken);
        return overdue.Count;
    }
}

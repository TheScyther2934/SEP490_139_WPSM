using Application.Persistence;
using Domain.Entities;
using Domain.Rules;
using Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

/// <summary>Reads of the Manager assignments, and the gate that keeps co-operators (and Managers who have not accepted) read-only.</summary>
public sealed class ManagerAssignmentReads(WpsmDbContext db) : IManagerAssignmentReads, IOperatorGate
{
    private async Task<IReadOnlyDictionary<int, string>> NamesAsync(IEnumerable<int> ids, CancellationToken cancellationToken)
    {
        var list = ids.Distinct().ToList();
        return await db.Users.AsNoTracking().Where(u => list.Contains(u.UserId)).ToDictionaryAsync(u => u.UserId, u => u.FullName, cancellationToken);
    }

    private static ManagerAssignmentView View(ManagerAssignment a, IReadOnlyDictionary<int, string> names) =>
        new(a.ManagerAssignmentId, a.Kind, a.Status, a.ManagerId, names.GetValueOrDefault(a.ManagerId, ""), a.FromManagerId is { } f ? names.GetValueOrDefault(f) : null,
            names.GetValueOrDefault(a.RequestedBy, ""), a.RequestedAt, a.DueAt, a.Note, a.RespondedAt, a.ResponseNote);

    public async Task<EventAssignmentView?> GetForEventAsync(string projectCode, int userId, string role, CancellationToken cancellationToken = default)
    {
        var p = await db.WeddingProjects.AsNoTracking().Where(x => x.ProjectCode == projectCode.Trim())
            .Select(x => new { x.ProjectId, x.ProjectCode, x.ManagerId, x.AwaitingManagerSince, x.Status,
                CoOperator = x.ProjectManagers.Any(pm => pm.ManagerId == userId && pm.RemovedAt == null && pm.Role == CoOperatorPolicy.CoManager) })
            .FirstOrDefaultAsync(cancellationToken);
        if (p is null) return null;
        var rows = await db.ManagerAssignments.AsNoTracking().Where(a => a.ProjectId == p.ProjectId).OrderByDescending(a => a.RequestedAt).ThenByDescending(a => a.ManagerAssignmentId)
            .Take(30).ToListAsync(cancellationToken);
        var pending = rows.FirstOrDefault(a => a.Status == ManagerAssignmentStatus.Pending);
        if (role == AccountPolicy.Manager && p.ManagerId != userId && !p.CoOperator && pending?.ManagerId != userId) return null;
        if (role is not (AccountPolicy.Manager or AccountPolicy.Admin or AccountPolicy.Accountant)) return null;
        var names = await NamesAsync(rows.SelectMany(a => new[] { a.ManagerId, a.RequestedBy, a.FromManagerId ?? a.ManagerId }).Append(p.ManagerId), cancellationToken);
        var isManager = role == AccountPolicy.Manager;
        var ended = p.Status is EventStatus.Cancelled or "Settled" or "Closed";
        return new EventAssignmentView(p.ProjectCode, p.ManagerId, names.GetValueOrDefault(p.ManagerId, ""), p.AwaitingManagerSince is null, p.AwaitingManagerSince,
            pending is null ? null : View(pending, names), rows.Select(a => View(a, names)).ToList(),
            CanAnswer: isManager && pending?.ManagerId == userId,
            CanHandOver: isManager && !ended && pending is null && ManagerAssignmentPolicy.CanOperate(p.ManagerId, p.AwaitingManagerSince, userId),
            CanCancelHandover: isManager && pending is { Kind: ManagerAssignmentKinds.Handover } && pending.FromManagerId == userId,
            CanReassign: role == AccountPolicy.Accountant && !ended && p.AwaitingManagerSince is not null,
            IsCoOperator: isManager && p.CoOperator);
    }

    public async Task<IReadOnlyList<AwaitingManagerRow>> ListAwaitingAsync(CancellationToken cancellationToken = default)
    {
        var events = await db.WeddingProjects.AsNoTracking().Where(p => p.AwaitingManagerSince != null && p.Status != EventStatus.Cancelled)
            .OrderBy(p => p.AwaitingManagerSince)
            .Select(p => new { p.ProjectId, p.ProjectCode, Customer = p.Customer.FullName, p.EventDate, Hall = p.Hall.Name, p.Status, p.ManagerId, Manager = p.Manager.FullName,
                Since = p.AwaitingManagerSince!.Value })
            .Take(200).ToListAsync(cancellationToken);
        var ids = events.Select(e => e.ProjectId).ToList();
        var latest = (await db.ManagerAssignments.AsNoTracking().Where(a => ids.Contains(a.ProjectId)).ToListAsync(cancellationToken))
            .GroupBy(a => a.ProjectId).ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.RequestedAt).ThenByDescending(a => a.ManagerAssignmentId).First());
        return events.Select(e =>
        {
            var a = latest.GetValueOrDefault(e.ProjectId);
            var state = a?.Status switch { ManagerAssignmentStatus.Pending => "Waiting", ManagerAssignmentStatus.Refused => "Refused", ManagerAssignmentStatus.Expired => "Expired", _ => "Unassigned" };
            return new AwaitingManagerRow(e.ProjectCode, e.Customer, e.EventDate, e.Hall, e.Status, e.ManagerId, e.Manager, e.Since, state,
                a?.Status == ManagerAssignmentStatus.Pending ? a.DueAt : null, a?.ResponseNote);
        }).ToList();
    }

    public async Task<IReadOnlyList<MyAssignmentRow>> ListMinePendingAsync(int managerId, CancellationToken cancellationToken = default)
    {
        var rows = await db.ManagerAssignments.AsNoTracking().Where(a => a.ManagerId == managerId && a.Status == ManagerAssignmentStatus.Pending)
            .OrderBy(a => a.DueAt)
            .Select(a => new { a.Project.ProjectCode, Customer = a.Project.Customer.FullName, a.Project.EventDate, Hall = a.Project.Hall.Name, a.Kind, a.FromManagerId, a.DueAt, a.Note })
            .ToListAsync(cancellationToken);
        var names = await NamesAsync(rows.Where(r => r.FromManagerId != null).Select(r => r.FromManagerId!.Value), cancellationToken);
        return rows.Select(r => new MyAssignmentRow(r.ProjectCode, r.Customer, r.EventDate, r.Hall, r.Kind, r.FromManagerId is { } f ? names.GetValueOrDefault(f) : null, r.DueAt, r.Note))
            .ToList();
    }

    public async Task<string?> RefusalAsync(string projectCode, int managerId, CancellationToken cancellationToken = default)
    {
        var p = await db.WeddingProjects.AsNoTracking().Where(x => x.ProjectCode == projectCode)
            .Select(x => new { x.ManagerId, x.AwaitingManagerSince, Manager = x.Manager.FullName }).FirstOrDefaultAsync(cancellationToken);
        if (p is null) return null;
        if (ManagerAssignmentPolicy.CanOperate(p.ManagerId, p.AwaitingManagerSince, managerId)) return "";
        return p.ManagerId == managerId
            ? "Bạn chưa nhận sự kiện này. Hãy bấm Nhận ở trang sự kiện trước khi thao tác."
            : $"Bạn chỉ xem được sự kiện này. Người phụ trách là {p.Manager}.";
    }
}

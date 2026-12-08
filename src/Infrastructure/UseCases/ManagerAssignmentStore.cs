using Application.Persistence;
using Application.UseCases.Assignments;
using Domain.Entities;
using Domain.Enums;
using Domain.Rules;
using Domain.Services;
using Infrastructure.Persistence;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.UseCases;

/// <summary>Manager assignment data: the event with its operator rows, the pending request, overdue requests for the hourly job.</summary>
public sealed class ManagerAssignmentStore(WpsmDbContext db) : IManagerAssignmentStore
{
    public Task<WeddingProject?> GetEventAsync(string projectCode, CancellationToken cancellationToken = default) =>
        db.WeddingProjects.Include(p => p.ProjectManagers).FirstOrDefaultAsync(p => p.ProjectCode == projectCode.Trim(), cancellationToken);

    public Task<ManagerAssignment?> GetPendingAsync(int projectId, CancellationToken cancellationToken = default) =>
        db.ManagerAssignments.FirstOrDefaultAsync(a => a.ProjectId == projectId && a.Status == ManagerAssignmentStatus.Pending, cancellationToken);

    public async Task<IReadOnlyList<ManagerAssignment>> GetOverdueAsync(DateTime nowUtc, CancellationToken cancellationToken = default) =>
        await db.ManagerAssignments.Include(a => a.Project).Where(a => a.Status == ManagerAssignmentStatus.Pending && a.DueAt <= nowUtc).ToListAsync(cancellationToken);

    public Task<bool> IsActiveManagerAsync(int userId, CancellationToken cancellationToken = default) =>
        db.Users.AnyAsync(u => u.UserId == userId && u.Role == AccountPolicy.Manager && u.Status == "Active", cancellationToken);

    public async Task<string> GetUserNameAsync(int userId, CancellationToken cancellationToken = default) =>
        await db.Users.AsNoTracking().Where(u => u.UserId == userId).Select(u => u.FullName).FirstOrDefaultAsync(cancellationToken) ?? "";

    public void Add(ManagerAssignment assignment) => db.ManagerAssignments.Add(assignment);
}

/// <summary>Wording and recipients of the assignment messages (staged, saved by the use case).</summary>
public sealed class ManagerAssignmentMessages(WpsmDbContext db) : IManagerAssignmentMessages
{

    private async Task NotifyAccountantsAsync(string message, string projectCode, CancellationToken cancellationToken)
    {
        foreach (var id in await db.Users.AsNoTracking().Where(u => u.Role == AccountPolicy.Accountant && u.Status == "Active").Select(u => u.UserId).ToListAsync(cancellationToken))
            OperationsSupport.Notify(db, id, NotificationTypes.Delegation, message, "/accountant/assignments");
    }

    public Task RequestedAsync(ManagerAssignment request, string projectCode, string? fromName, CancellationToken cancellationToken = default)
    {
        var due = VietnamTime.ConvertUtcToVietnam(request.DueAt);
        OperationsSupport.Notify(db, request.ManagerId, NotificationTypes.Delegation, request.Kind == ManagerAssignmentKinds.Handover
                ? $"{fromName} muốn chuyển giao sự kiện {projectCode} cho bạn: {request.Note}. Nhận hoặc từ chối trước {due:HH:mm dd/MM/yyyy}."
                : $"Bạn được giao phụ trách sự kiện {projectCode}. Hãy bấm Nhận hoặc Từ chối trước {due:HH:mm dd/MM/yyyy}.",
            OperationsSupport.Links.ManagerProject(projectCode));
        return Task.CompletedTask;
    }

    public async Task AcceptedAsync(ManagerAssignment request, string projectCode, string managerName, CancellationToken cancellationToken = default)
    {
        if (request.Kind == ManagerAssignmentKinds.Handover && request.FromManagerId is { } from)
            OperationsSupport.Notify(db, from, NotificationTypes.Delegation, $"{managerName} đã nhận chuyển giao sự kiện {projectCode}.", OperationsSupport.Links.ManagerHome);
        await NotifyAccountantsAsync(request.Kind == ManagerAssignmentKinds.Handover
            ? $"[{projectCode}] {managerName} đã nhận chuyển giao, là quản lý phụ trách mới."
            : $"[{projectCode}] {managerName} đã nhận phụ trách sự kiện.", projectCode, cancellationToken);
    }

    public async Task NotTakenAsync(ManagerAssignment request, string projectCode, string managerName, CancellationToken cancellationToken = default)
    {
        var why = request.Status == ManagerAssignmentStatus.Expired ? "quá 24 giờ chưa nhận" : $"từ chối: {request.ResponseNote}";
        if (request.Kind == ManagerAssignmentKinds.Handover && request.FromManagerId is { } from)
        {
            OperationsSupport.Notify(db, from, NotificationTypes.Delegation, $"[{projectCode}] {managerName} không nhận chuyển giao ({why}). Bạn vẫn phụ trách sự kiện.",
                OperationsSupport.Links.ManagerProject(projectCode));
            return;
        }
        await NotifyAccountantsAsync($"[{projectCode}] {managerName} {why}. Hãy chọn quản lý khác.", projectCode, cancellationToken);
    }

    public Task CancelledAsync(ManagerAssignment request, string projectCode, CancellationToken cancellationToken = default)
    {
        OperationsSupport.Notify(db, request.ManagerId, NotificationTypes.Delegation,
            $"Yêu cầu nhận sự kiện {projectCode} đã hủy ({request.ResponseNote}). Bạn không cần làm gì.", OperationsSupport.Links.ManagerHome);
        return Task.CompletedTask;
    }
}

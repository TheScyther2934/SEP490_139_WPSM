using System.Net;
using Application.Persistence;
using Application.UseCases.EventStages;
using Domain.Entities;
using Domain.Enums;
using Domain.Rules;
using Domain.Services;
using Infrastructure.Email;
using Infrastructure.Persistence;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.UseCases;

/// <summary>Stage-2 adjustment proposals: the pending one of an event, a proposal with its event for the customer's answer.</summary>
public sealed class ServiceAdjustmentStore(WpsmDbContext db) : IServiceAdjustmentStore
{
    public Task<ServiceAdjustment?> GetPendingAsync(int projectId, CancellationToken cancellationToken = default) =>
        db.ServiceAdjustments.FirstOrDefaultAsync(a => a.ProjectId == projectId && a.Status == ServiceAdjustmentStatus.Pending, cancellationToken);

    public Task<ServiceAdjustment?> GetWithEventAsync(int adjustmentId, CancellationToken cancellationToken = default) =>
        db.ServiceAdjustments.Include(a => a.Project).ThenInclude(p => p.SpecItems).Include(a => a.Project).ThenInclude(p => p.Terms)
            .FirstOrDefaultAsync(a => a.ServiceAdjustmentId == adjustmentId, cancellationToken);

    public void Add(ServiceAdjustment adjustment) => db.ServiceAdjustments.Add(adjustment);
}

/// <summary>Wording and recipients of the proposal messages (staged, saved by the use case; email through the outbox).</summary>
public sealed class ServiceAdjustmentMessages(WpsmDbContext db, IEmailOutbox emailOutbox, EmailOptions emailOptions) : IServiceAdjustmentMessages
{
    private string BaseUrl => emailOptions.PublicBaseUrl?.TrimEnd('/') ?? "http://localhost:5173";

    private async Task<List<int>> OperatorsAsync(WeddingProject project, CancellationToken cancellationToken)
    {
        var ids = await db.ProjectManagers.AsNoTracking().Where(pm => pm.ProjectId == project.ProjectId && pm.RemovedAt == null).Select(pm => pm.ManagerId).ToListAsync(cancellationToken);
        return ids.Append(project.ManagerId).Distinct().ToList();
    }

    public async Task ProposedAsync(WeddingProject project, ServiceAdjustment adjustment, CancellationToken cancellationToken = default)
    {
        var change = $"{EventStageRules.Vnd(adjustment.TotalBefore)} → {EventStageRules.Vnd(adjustment.TotalAfter)}";
        OperationsSupport.Notify(db, project.CustomerId, NotificationTypes.StageReminder,
            $"Sự kiện {project.ProjectCode}: người phụ trách đề xuất điều chỉnh dịch vụ ({change}). Hãy xem và xác nhận trước ngày {adjustment.ExpiresOn:dd/MM/yyyy}.",
            OperationsSupport.Links.CustomerEvent);
        var customer = await db.Users.AsNoTracking().Where(u => u.UserId == project.CustomerId).Select(u => new { u.Email, u.FullName }).FirstOrDefaultAsync(cancellationToken);
        if (customer is null) return;
        static string e(string? s) => WebUtility.HtmlEncode(s ?? "");
        emailOutbox.Enqueue(customer.Email, $"Đề xuất điều chỉnh dịch vụ sự kiện {project.ProjectCode}", $"""
            <p>Xin chào {e(customer.FullName)},</p>
            <p>Theo yêu cầu của bạn, người phụ trách đã đề xuất điều chỉnh dịch vụ của sự kiện <strong>{e(project.ProjectCode)}</strong>.
            Tổng giá trị: <strong>{e(change)}</strong>.</p>
            <p>Ghi chú: {e(adjustment.Note)}</p>
            <p>Thay đổi chỉ có hiệu lực khi bạn xác nhận trên <a href="{e(BaseUrl)}/customer/event">trang sự kiện</a>, trước ngày
            <strong>{adjustment.ExpiresOn:dd/MM/yyyy}</strong> (ngày khóa dịch vụ). Sau ngày đó đề xuất hết hiệu lực.</p>
            """, "Reminder", project.ProjectId);
    }

    public Task WithdrawnAsync(WeddingProject project, ServiceAdjustment adjustment, CancellationToken cancellationToken = default)
    {
        OperationsSupport.Notify(db, project.CustomerId, NotificationTypes.StageReminder,
            $"Sự kiện {project.ProjectCode}: người phụ trách đã rút lại đề xuất điều chỉnh dịch vụ. Dịch vụ giữ như cũ.", OperationsSupport.Links.CustomerEvent);
        return Task.CompletedTask;
    }

    public async Task ConfirmedAsync(WeddingProject project, ServiceAdjustment adjustment, CancellationToken cancellationToken = default)
    {
        var change = $"{EventStageRules.Vnd(adjustment.TotalBefore)} → {EventStageRules.Vnd(adjustment.TotalAfter)}";
        foreach (var id in await OperatorsAsync(project, cancellationToken))
            OperationsSupport.Notify(db, id, NotificationTypes.StageReminder, $"[{project.ProjectCode}] Khách đã xác nhận điều chỉnh dịch vụ: {change}.",
                OperationsSupport.Links.ManagerProject(project.ProjectCode) + "/specification");
        foreach (var id in await db.Users.AsNoTracking().Where(u => u.Role == AccountPolicy.Accountant && u.Status == "Active").Select(u => u.UserId).ToListAsync(cancellationToken))
            OperationsSupport.Notify(db, id, NotificationTypes.Payment, $"[{project.ProjectCode}] Giá trị hợp đồng sau điều chỉnh (khách đã xác nhận): {change}.",
                $"/accountant/projects/{Uri.EscapeDataString(project.ProjectCode)}");
    }

    public async Task RejectedAsync(WeddingProject project, ServiceAdjustment adjustment, CancellationToken cancellationToken = default)
    {
        foreach (var id in await OperatorsAsync(project, cancellationToken))
            OperationsSupport.Notify(db, id, NotificationTypes.StageReminder, $"[{project.ProjectCode}] Khách từ chối đề xuất điều chỉnh: {adjustment.ResponseNote}",
                OperationsSupport.Links.ManagerProject(project.ProjectCode) + "/specification");
    }
}

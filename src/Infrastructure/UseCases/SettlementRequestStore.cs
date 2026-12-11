using System.Net;
using Application.Persistence;
using Application.UseCases;
using Application.UseCases.Settlement;
using Domain.Entities;
using Domain.Enums;
using Domain.Rules;
using Domain.Services;
using Infrastructure.Email;
using Infrastructure.Persistence;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.UseCases;

/// <summary>Settlement request (MSKTT) data: the event, its requests, the payment code serial shared with the deposits, evidence files.</summary>
public sealed class SettlementRequestStore(WpsmDbContext db, IFileService files) : ISettlementRequestStore
{
    private IQueryable<WeddingProject> Events() =>
        db.WeddingProjects.Include(p => p.Customer).Include(p => p.Manager).Include(p => p.Hall).Include(p => p.Slot)
            .Include(p => p.Payments).ThenInclude(p => p.RecordedByNavigation)
            .Include(p => p.AddonContracts);

    public Task<WeddingProject?> GetEventAsync(string projectCode, CancellationToken cancellationToken = default) =>
        Events().FirstOrDefaultAsync(p => p.ProjectCode == projectCode.Trim(), cancellationToken);

    public Task<bool> HasActiveRequestAsync(int projectId, CancellationToken cancellationToken = default) =>
        db.PaymentRequests.AnyAsync(r => r.ProjectId == projectId && r.Kind == PaymentKinds.Settlement && r.Status != PaymentRequestStatus.Cancelled, cancellationToken);

    public async Task<PaymentRequest?> GetRequestAsync(int requestId, CancellationToken cancellationToken = default)
    {
        var request = await db.PaymentRequests.FirstOrDefaultAsync(r => r.PaymentRequestId == requestId && r.Kind == PaymentKinds.Settlement, cancellationToken);
        if (request?.ProjectId is { } projectId) request.Project = await Events().FirstAsync(p => p.ProjectId == projectId, cancellationToken);
        return request;
    }

    public async Task<long> NextPaymentSerialAsync(CancellationToken cancellationToken = default) =>
        await db.Database.SqlQueryRaw<long>($"SELECT nextval('\"{WpsmDbContext.PaymentCodeSerial}\"') AS \"Value\"").SingleAsync(cancellationToken);

    public async Task<string> GetPaymentCodePrefixAsync(CancellationToken cancellationToken = default) =>
        await db.SystemSettings.AsNoTracking().Where(s => s.SettingKey == "PaymentCodePrefix").Select(s => s.SettingValue).FirstOrDefaultAsync(cancellationToken)
            ?? PaymentCodePolicy.DefaultPrefix;

    public async Task<string> GetUserNameAsync(int userId, CancellationToken cancellationToken = default) =>
        await db.Users.AsNoTracking().Where(u => u.UserId == userId).Select(u => u.FullName).FirstOrDefaultAsync(cancellationToken) ?? "";

    public Task<StoredFileView> StoreEvidenceAsync(int projectId, UploadedFile file, int uploadedBy, CancellationToken cancellationToken = default) =>
        files.StoreAsync(projectId, "PaymentEvidence", file.FileName, file.Content, uploadedBy, cancellationToken);

    public void Add(PaymentRequest request) => db.PaymentRequests.Add(request);
    public void Add(PaymentEvidence evidence) => db.PaymentEvidences.Add(evidence);
}

/// <summary>Wording and recipients of the settlement request messages (staged, saved by the use case; email through the outbox).</summary>
public sealed class SettlementMessages(WpsmDbContext db, IEmailOutbox emailOutbox, EmailOptions emailOptions) : ISettlementMessages
{
    private string BaseUrl => emailOptions.PublicBaseUrl?.TrimEnd('/') ?? "http://localhost:5173";
    private static string AccountantLink(int requestId) => $"/accountant/settlements/{requestId}";

    private async Task NotifyAccountantsAsync(string message, int requestId, CancellationToken cancellationToken)
    {
        foreach (var id in await db.Users.AsNoTracking().Where(u => u.Role == AccountPolicy.Accountant && u.Status == "Active").Select(u => u.UserId).ToListAsync(cancellationToken))
            OperationsSupport.Notify(db, id, NotificationTypes.Payment, message, AccountantLink(requestId));
    }

    public Task OperationsReportedAsync(SettlementNotice n, string managerName, CancellationToken cancellationToken = default) =>
        NotifyAccountantsAsync($"[{n.ProjectCode}] {managerName} báo đã điều hành xong. Phiếu tất toán {n.Code} {EventStageRules.Vnd(n.Amount)} chờ duyệt.",
            n.RequestId, cancellationToken);

    public Task SettlementReturnedAsync(SettlementNotice n, string reason, CancellationToken cancellationToken = default)
    {
        OperationsSupport.Notify(db, n.ManagerId, NotificationTypes.Payment,
            $"[{n.ProjectCode}] Kế toán trả lại phiếu tất toán {n.Code}: {reason}. Sửa xong hãy báo điều hành xong lại.",
            OperationsSupport.Links.ManagerPayments(n.ProjectCode));
        return Task.CompletedTask;
    }

    public Task SettlementSentAsync(SettlementNotice n, CancellationToken cancellationToken = default)
    {
        var due = n.DueDate is { } d ? $", hạn {d:dd/MM/yyyy}" : "";
        OperationsSupport.Notify(db, n.CustomerId, NotificationTypes.Payment,
            $"Sự kiện {n.ProjectCode} đã hoàn tất. Phiếu tất toán {EventStageRules.Vnd(n.Amount)}{due}: chuyển khoản với nội dung {n.Code} hoặc trả tiền mặt tại quầy.",
            OperationsSupport.Links.CustomerPayments);
        OperationsSupport.Notify(db, n.ManagerId, NotificationTypes.Payment,
            $"[{n.ProjectCode}] Kế toán đã duyệt và gửi phiếu tất toán {n.Code} {EventStageRules.Vnd(n.Amount)} cho khách.", OperationsSupport.Links.ManagerPayments(n.ProjectCode));
        static string e(string? s) => WebUtility.HtmlEncode(s ?? "");
        emailOutbox.Enqueue(n.CustomerEmail, $"Phiếu tất toán sự kiện {n.ProjectCode}: {EventStageRules.Vnd(n.Amount)}", $"""
            <p>Xin chào {e(n.CustomerName)},</p>
            <p>Cảm ơn bạn đã tổ chức tiệc cưới cùng chúng tôi. Sự kiện <strong>{e(n.ProjectCode)}</strong> đã hoàn tất, số tiền tất toán còn lại là
            <strong>{e(EventStageRules.Vnd(n.Amount))}</strong>{e(due)}.</p>
            <p>Chuyển khoản: <strong>{e(n.BankName ?? "")}</strong> · số tài khoản <strong>{e(n.AccountNumber ?? "")}</strong> · chủ tài khoản {e(n.AccountHolder ?? "")}<br>
            Nội dung chuyển khoản (bắt buộc, đúng từng ký tự): <strong>{e(n.Code)}</strong></p>
            {(n.QrUrl is null ? "" : $"<p><img src=\"{e(n.QrUrl)}\" alt=\"Mã QR chuyển khoản {e(n.Code)}\" width=\"240\" height=\"240\"></p>")}
            <p>Bạn cũng có thể trả tiền mặt tại quầy. Chi tiết xem tại <a href="{e(BaseUrl)}/customer/payments">trang thanh toán</a>.</p>
            """, "PaymentRequest", n.ProjectId);
        return Task.CompletedTask;
    }

    public async Task SettlementPaidAsync(SettlementNotice n, string method, CancellationToken cancellationToken = default)
    {
        var how = method == PaymentMethods.Cash ? "tiền mặt" : "chuyển khoản";
        OperationsSupport.Notify(db, n.ManagerId, NotificationTypes.Payment,
            $"[{n.ProjectCode}] Khách đã tất toán {EventStageRules.Vnd(n.Amount)} ({how}). Sự kiện đã tất toán.", OperationsSupport.Links.ManagerPayments(n.ProjectCode));
        await NotifyAccountantsAsync($"[{n.ProjectCode}] Phiếu tất toán {n.Code} đã thanh toán {EventStageRules.Vnd(n.Amount)} ({how}).", n.RequestId, cancellationToken);
    }
}

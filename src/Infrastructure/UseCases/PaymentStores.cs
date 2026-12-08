using System.Net;
using System.Text.Encodings.Web;
using System.Text.Json;
using Application.Persistence;
using Application.UseCases.Payments;
using Domain.Entities;
using Infrastructure.Auditing;
using Infrastructure.Email;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.UseCases;

/// <summary>Stages payment log lines on the context: they commit with the change they describe, or not at all.</summary>
public sealed class PaymentLogWriter(WpsmDbContext db, IAuditActor actor) : IPaymentLog
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public void Write(PaymentLogEntry entry) => db.PaymentLogs.Add(new PaymentLog
    {
        OccurredAt = DateTime.UtcNow,
        Action = entry.Action,
        Message = entry.Message.Length > 500 ? entry.Message[..500] : entry.Message,
        Detail = entry.Detail is null ? null : JsonSerializer.Serialize(entry.Detail, Json),
        PaymentRequestId = entry.PaymentRequestId,
        PaymentCode = entry.PaymentCode,
        BankTransactionId = entry.BankTransactionId,
        PaymentIssueId = entry.PaymentIssueId,
        ProjectId = entry.ProjectId,
        ActorUserId = actor.UserId,
        ActorName = Truncate(actor.Name ?? "Hệ thống", 100),
        ActorRole = Truncate(actor.Role ?? "System", 20),
        IpAddress = actor.IpAddress is { } ip ? Truncate(ip, 45) : null,
        CorrelationId = entry.CorrelationId
    });

    private static string Truncate(string value, int max) => value.Length > max ? value[..max] : value;
}

public sealed class PaymentMessages(WpsmDbContext db, IEmailOutbox outbox, IAuditActor actor) : IPaymentMessages
{
    public async Task SepayConnectionChangedAsync(string summary, CancellationToken cancellationToken = default)
    {
        var recipients = await db.Users.AsNoTracking().Where(u => u.Role == "Admin" && u.Status == "Active")
            .Select(u => new { u.Email, u.FullName }).ToListAsync(cancellationToken);
        var by = WebUtility.HtmlEncode(actor.Name ?? "Hệ thống");
        var when = Domain.Services.VietnamTime.GetVietnamNow().ToString("HH:mm dd/MM/yyyy");
        foreach (var r in recipients)
            outbox.Enqueue(r.Email, "WPSM: kết nối SePay đã thay đổi", $"""
                <p>Xin chào {WebUtility.HtmlEncode(r.FullName)},</p>
                <p>Kết nối SePay (theo dõi tiền về) vừa được <strong>{by}</strong> thay đổi lúc {when}: {WebUtility.HtmlEncode(summary)}.</p>
                <p>Nếu bạn không biết về thay đổi này, hãy kiểm tra ngay mục Kết nối SePay và nhật ký thanh toán.</p>
                """, "PaymentRequest", null);
    }

    public async Task PaymentAccountChangedAsync(string? oldAccount, string newAccount, CancellationToken cancellationToken = default)
    {
        // Admins and accountants: the accountants issue the payment requests that carry this account.
        var recipients = await db.Users.AsNoTracking().Where(u => (u.Role == "Admin" || u.Role == "Accountant") && u.Status == "Active")
            .Select(u => new { u.Email, u.FullName }).ToListAsync(cancellationToken);
        var by = WebUtility.HtmlEncode(actor.Name ?? "Hệ thống");
        var when = Domain.Services.VietnamTime.GetVietnamNow().ToString("HH:mm dd/MM/yyyy");
        foreach (var r in recipients)
            // Kind "PaymentRequest": CK_EmailOutbox_Kind lists the allowed kinds (L-30).
            outbox.Enqueue(r.Email, "WPSM: tài khoản nhận tiền đã thay đổi", $"""
                <p>Xin chào {WebUtility.HtmlEncode(r.FullName)},</p>
                <p>Tài khoản ngân hàng nhận tiền của WPSM vừa được <strong>{by}</strong> thay đổi lúc {when}.</p>
                <p>Trước: <strong>{WebUtility.HtmlEncode(oldAccount ?? "(chưa có)")}</strong><br>Sau: <strong>{WebUtility.HtmlEncode(newAccount)}</strong></p>
                <p>Nếu bạn không biết về thay đổi này, hãy kiểm tra ngay trong mục Tài khoản nhận tiền và nhật ký thanh toán.</p>
                """, "PaymentRequest", null);
    }
}

public sealed class PaymentAccountStore(WpsmDbContext db) : IPaymentAccountStore
{
    public Task<PaymentAccount?> GetActiveAsync(CancellationToken cancellationToken = default) =>
        db.PaymentAccounts.SingleOrDefaultAsync(a => a.IsActive, cancellationToken);

    public void Add(PaymentAccount account) => db.PaymentAccounts.Add(account);
}

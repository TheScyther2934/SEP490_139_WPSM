using Application.Persistence;
using Domain.Entities;
using Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

/// <summary>Payment screens (read): receiving account with its history, and the payment log.</summary>
public sealed class PaymentReadRepository(WpsmDbContext db, Application.UseCases.Payments.ISepaySettingsStore sepay) : IPaymentReadRepository
{
    private static readonly TimeZoneInfo VnTz = Domain.Services.VietnamTime.VietnamTimeZone;
    private static DateTime StartUtc(DateOnly date) => TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue), VnTz);

    public async Task<PaymentAccountsView> GetAccountsAsync(CancellationToken cancellationToken = default)
    {
        var rows = await db.PaymentAccounts.AsNoTracking().OrderByDescending(a => a.IsActive).ThenByDescending(a => a.CreatedAt).ThenByDescending(a => a.PaymentAccountId)
            .Select(a => new PaymentAccountView(a.PaymentAccountId, a.BankBin, a.BankName, a.AccountNumber, a.AccountHolder, a.IsActive,
                DateTime.SpecifyKind(a.CreatedAt, DateTimeKind.Utc),
                db.Users.Where(u => u.UserId == a.CreatedBy).Select(u => u.FullName).FirstOrDefault() ?? "",
                a.IsActive || a.UpdatedAt == null ? null : DateTime.SpecifyKind(a.UpdatedAt.Value, DateTimeKind.Utc),
                a.IsActive ? null : db.Users.Where(u => u.UserId == a.UpdatedBy).Select(u => u.FullName).FirstOrDefault(),
                a.ProviderVerifiedAt == null ? null : DateTime.SpecifyKind(a.ProviderVerifiedAt.Value, DateTimeKind.Utc)))
            .ToListAsync(cancellationToken);
        var banks = PaymentAccountPolicy.Banks.Select(b => new BankView(b.Bin, b.ShortName, b.Name)).ToList();
        var credentials = await sepay.GetAsync(cancellationToken);
        return new PaymentAccountsView(rows.FirstOrDefault(r => r.Active), rows.Where(r => !r.Active).ToList(), banks,
            new PaymentMonitoringView(SepayPolicy.Provider, credentials.ApiToken is not null, credentials.TokenSource));
    }

    public async Task<PaymentLogPage> SearchLogsAsync(PaymentLogQuery query, CancellationToken cancellationToken = default)
    {
        var logs = db.PaymentLogs.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var like = SqlLike.Contains(query.Search.Trim());
            logs = logs.Where(x => EF.Functions.ILike(x.Message, like) || EF.Functions.ILike(x.ActorName, like)
                || (x.PaymentCode != null && EF.Functions.ILike(x.PaymentCode, like))
                || (x.ProjectId != null && db.WeddingProjects.Any(p => p.ProjectId == x.ProjectId && EF.Functions.ILike(p.ProjectCode, like))));
        }
        if (!string.IsNullOrWhiteSpace(query.Action)) logs = logs.Where(x => x.Action == query.Action);
        if (query.From is { } from) { var start = StartUtc(from); logs = logs.Where(x => x.OccurredAt >= start); }
        if (query.To is { } to) { var end = StartUtc(to.AddDays(1)); logs = logs.Where(x => x.OccurredAt < end); }

        var pageSize = Math.Clamp(query.PageSize, 10, 100);
        var total = await logs.CountAsync(cancellationToken);
        var page = Math.Clamp(query.Page, 1, Math.Max(1, (int)Math.Ceiling(total / (double)pageSize)));
        // Order and page on the entity, project last (L-21).
        var items = await logs.OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.PaymentLogId).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new PaymentLogView(x.PaymentLogId, DateTime.SpecifyKind(x.OccurredAt, DateTimeKind.Utc), x.Action, x.Message, x.Detail, x.PaymentCode,
                x.PaymentRequestId, x.BankTransactionId, x.PaymentIssueId,
                db.WeddingProjects.Where(p => p.ProjectId == x.ProjectId).Select(p => p.ProjectCode).FirstOrDefault(),
                x.ActorName, x.ActorRole, x.IpAddress, x.CorrelationId))
            .ToListAsync(cancellationToken);
        var actions = await db.PaymentLogs.AsNoTracking().Select(x => x.Action).Distinct().OrderBy(a => a).ToListAsync(cancellationToken);
        return new PaymentLogPage(items, total, page, pageSize, actions);
    }
}

using Application.UseCases.Payments;
using Domain.Entities;
using Domain.Rules;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.UseCases;

public sealed class BankTransactionStore(WpsmDbContext db) : IBankTransactionStore, IReconcileStore
{
    public async Task<IReadOnlyList<int>> GetPendingTransactionIdsAsync(DateTime receivedBeforeUtc, CancellationToken cancellationToken = default) =>
        await db.BankTransactions.Where(t => t.MatchStatus == BankMatchStatus.Pending && t.ReceivedAt < receivedBeforeUtc)
            .OrderBy(t => t.BankTransactionId).Select(t => t.BankTransactionId).Take(200).ToListAsync(cancellationToken);

    public async Task<ReconcileLastRun?> GetLastRunAsync(CancellationToken cancellationToken = default) =>
        await db.PaymentLogs.AsNoTracking().Where(l => l.Action == PaymentLogActions.ReconcileRun).OrderByDescending(l => l.PaymentLogId)
            .Select(l => new ReconcileLastRun(DateTime.SpecifyKind(l.OccurredAt, DateTimeKind.Utc), l.Message, l.ActorName)).FirstOrDefaultAsync(cancellationToken);

    public Task<bool> ExistsAsync(string provider, string providerTransactionId, CancellationToken cancellationToken = default) =>
        db.BankTransactions.AnyAsync(t => t.Provider == provider && t.ProviderTransactionId == providerTransactionId, cancellationToken);

    public void Add(BankTransaction transaction) => db.BankTransactions.Add(transaction);

    public void Add(PaymentIssue issue) => db.PaymentIssues.Add(issue);

    public Task<BankTransaction?> GetAsync(int id, CancellationToken cancellationToken = default) =>
        db.BankTransactions.SingleOrDefaultAsync(t => t.BankTransactionId == id, cancellationToken);

    public Task<PaymentRequest?> GetRequestByCodeAsync(string code, CancellationToken cancellationToken = default) =>
        db.PaymentRequests.Include(r => r.ContractDraft).SingleOrDefaultAsync(r => r.Code == code, cancellationToken);

    public async Task<IReadOnlyList<string>> GetReceivingAccountNumbersAsync(CancellationToken cancellationToken = default)
    {
        var since = DateTime.UtcNow.AddDays(-60);
        var active = await db.PaymentAccounts.Where(a => a.IsActive).Select(a => a.AccountNumber).ToListAsync(cancellationToken);
        var onRequests = await db.PaymentRequests.Where(r => r.AccountNumber != null && r.CreatedAt >= since).Select(r => r.AccountNumber!).Distinct().ToListAsync(cancellationToken);
        return active.Concat(onRequests).Distinct().ToList();
    }

    public async Task<string> GetPaymentCodePrefixAsync(CancellationToken cancellationToken = default) =>
        await db.SystemSettings.AsNoTracking().Where(s => s.SettingKey == "PaymentCodePrefix").Select(s => s.SettingValue).FirstOrDefaultAsync(cancellationToken)
            ?? PaymentCodePolicy.DefaultPrefix;
}

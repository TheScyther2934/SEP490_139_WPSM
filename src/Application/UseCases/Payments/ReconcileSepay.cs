using Domain.Entities;
using Domain.Rules;
using Domain.Services;

namespace Application.UseCases.Payments;

/// <summary>One transaction as the SePay user API lists it. TransactionDate: Vietnam time "yyyy-MM-dd HH:mm:ss"; Raw: the item as received.</summary>
public sealed record SepayTransaction(string ProviderId, string? Gateway, string? TransactionDate, string AccountNumber, string? SubAccount, string? Code,
    string? Content, string TransferType, decimal Amount, decimal? Accumulated, string? ReferenceCode, string? Description, string Raw);

/// <summary>
/// What one reconciliation did: transactions SePay listed, the new ones stored (a missed webhook), the stored ones to match now (new and
/// still Pending), and the error when SePay could not be asked (then nothing was fetched).
/// </summary>
public sealed record ReconcileReport(DateTime RanAt, DateTime SinceUtc, int Fetched, int Added, IReadOnlyList<int> ToMatch, string? Error);

/// <summary>Reads for the reconciliation: stored transactions waiting to be matched.</summary>
public interface IReconcileStore
{
    /// <summary>Transactions still Pending that were received before <paramref name="receivedBeforeUtc"/> (the webhook had its chance).</summary>
    Task<IReadOnlyList<int>> GetPendingTransactionIdsAsync(DateTime receivedBeforeUtc, CancellationToken cancellationToken = default);
    /// <summary>The latest reconciliation line of the payment log, shown next to the button; null before the first run.</summary>
    Task<ReconcileLastRun?> GetLastRunAsync(CancellationToken cancellationToken = default);
}

public sealed record ReconcileLastRun(DateTime At, string Message, string ActorName);

/// <summary>
/// Use case (hourly job, or the Accountant's "Đối soát ngay"): ask SePay for the money that arrived on the receiving accounts in the last
/// 48 hours and store any transaction the webhook missed, exactly like the webhook would (Source = Reconcile). Transactions already stored
/// are skipped by their SePay id, so running it twice adds nothing. Transactions left Pending (matching failed after the webhook) are matched
/// again. The caller matches the returned ids (and creates the event / settles, as after a webhook). Every run is written to the payment log.
/// </summary>
public sealed class ReconcileSepay(ISepaySettingsStore settings, ISepayClient sepay, IBankTransactionStore store, IReconcileStore reconcile,
    IPaymentLog log, IUnitOfWork unitOfWork)
{
    public static readonly TimeSpan Window = TimeSpan.FromHours(48);
    /// <summary>A Pending transaction younger than this may still be handled by its webhook call.</summary>
    public static readonly TimeSpan PendingGrace = TimeSpan.FromMinutes(5);

    /// <param name="byPerson">True for the button: a missing token or an unreachable SePay is an error shown on screen; the job only logs it.</param>
    public async Task<ReconcileReport> HandleAsync(bool byPerson, string correlationId, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var since = now - Window;
        var token = (await settings.GetAsync(cancellationToken)).ApiToken;
        var accounts = await store.GetReceivingAccountNumbersAsync(cancellationToken);
        var pending = await reconcile.GetPendingTransactionIdsAsync(now - PendingGrace, cancellationToken);

        string? error = null;
        var fetched = new List<SepayTransaction>();
        if (token is null) error = "Chưa có token API của SePay.";
        else if (accounts.Count == 0) error = "Chưa có tài khoản nhận tiền.";
        else
        {
            try
            {
                foreach (var account in accounts) fetched.AddRange(await sepay.GetTransactionsAsync(token, account, since, cancellationToken));
            }
            catch (SepayUnavailableException ex)
            {
                error = ex.TokenRejected ? "SePay từ chối token đang dùng." : "Không kết nối được SePay.";
            }
        }

        var added = new List<BankTransaction>();
        foreach (var item in fetched.Where(t => t.Amount > 0).DistinctBy(t => t.ProviderId))
        {
            if (await store.ExistsAsync(SepayPolicy.Provider, item.ProviderId, cancellationToken)) continue;
            var transaction = ToTransaction(item, now);
            store.Add(transaction);
            added.Add(transaction);
        }
        if (added.Count > 0) await unitOfWork.SaveChangesAsync(cancellationToken);
        foreach (var t in added)
            log.Write(new PaymentLogEntry(PaymentLogActions.WebhookReceived,
                $"Đối soát tìm thấy {(t.TransferType == "in" ? "tiền vào" : "tiền ra")} {EventStageRules.Vnd(t.Amount)} webhook chưa báo, nội dung \"{t.Content}\"",
                BankTransactionId: t.BankTransactionId, Detail: new { providerId = t.ProviderTransactionId, t.AccountNumber, source = t.Source }, CorrelationId: correlationId));

        var toMatch = added.Select(t => t.BankTransactionId).Concat(pending).Distinct().ToList();
        var summary = error is null
            ? $"Đối soát SePay {(byPerson ? "(bấm tay)" : "(hằng giờ)")}: {fetched.Count} giao dịch trong 48 giờ, {added.Count} giao dịch webhook bỏ sót, {pending.Count} giao dịch chờ khớp lại"
            : $"Đối soát SePay {(byPerson ? "(bấm tay)" : "(hằng giờ)")} không chạy được: {error}";
        log.Write(new PaymentLogEntry(PaymentLogActions.ReconcileRun, summary,
            Detail: new { since, accounts = accounts.Count, fetched = fetched.Count, added = added.Count, pending = pending.Count, error }, CorrelationId: correlationId));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (error is not null && byPerson && toMatch.Count == 0) throw new BusinessRuleException($"{error} Đã ghi vào nhật ký thanh toán.");
        return new ReconcileReport(now, since, fetched.Count, added.Count, toMatch, error);
    }

    private static BankTransaction ToTransaction(SepayTransaction item, DateTime now) => new()
    {
        Provider = SepayPolicy.Provider,
        ProviderTransactionId = Cut(item.ProviderId, 64)!,
        Source = BankTransactionSource.Reconcile,
        Gateway = Cut(item.Gateway, 50),
        TransactionDate = SepayPolicy.TransactionDateUtc(item.TransactionDate) ?? now,
        AccountNumber = Cut(item.AccountNumber, 30)!,
        SubAccount = Cut(item.SubAccount, 50),
        Code = Cut(item.Code, 50),
        Content = Cut(item.Content, 500),
        Description = Cut(item.Description, 1000),
        TransferType = item.TransferType == "out" ? "out" : "in",
        Amount = item.Amount,
        Accumulated = item.Accumulated,
        ReferenceCode = Cut(item.ReferenceCode, 100),
        RawPayload = item.Raw,
        ReceivedAt = now,
        MatchStatus = BankMatchStatus.Pending
    };

    private static string? Cut(string? value, int max) => value is null ? null : value.Length > max ? value[..max] : value;
}

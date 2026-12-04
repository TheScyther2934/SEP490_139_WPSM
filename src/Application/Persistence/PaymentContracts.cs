namespace Application.Persistence;

public sealed record PaymentAccountCommand(string? BankBin, string? AccountNumber, string? AccountHolder);

public sealed record BankView(string Bin, string ShortName, string Name);

/// <summary>A receiving account, current or retired. <see cref="ChangedByName"/> retired it (or created it for the active one).</summary>
public sealed record PaymentAccountView(int PaymentAccountId, string BankBin, string BankName, string AccountNumber, string AccountHolder, bool Active,
    DateTime CreatedAt, string CreatedByName, DateTime? RetiredAt, string? RetiredByName, DateTime? ProviderVerifiedAt = null);

/// <summary>Who watches incoming money: always SePay; Connected = a token is in force.</summary>
public sealed record PaymentMonitoringView(string Provider, bool Connected, string TokenSource);

public sealed record PaymentAccountsView(PaymentAccountView? Active, IReadOnlyList<PaymentAccountView> History, IReadOnlyList<BankView> Banks,
    PaymentMonitoringView? Monitoring = null);

/// <summary>Blank fields keep the current value.</summary>
public sealed record SepayConnectionCommand(string? ApiToken, string? WebhookSecret);

/// <summary>Super Admin view of the SePay connection: masked values and where they come from (Screen, Env, None).</summary>
public sealed record SepayConnectionView(bool TokenSet, string TokenMasked, string TokenSource, bool WebhookSecretSet, string WebhookSecretSource,
    bool EncryptionReady, bool StoredButUnreadable, DateTime? UpdatedAt, string? UpdatedByName);

public sealed record SepayAccountView(string BankBin, string BankShortName, string AccountNumber, string AccountHolder, bool Active, string? Label);

public sealed record PaymentLogView(long PaymentLogId, DateTime OccurredAt, string Action, string Message, string? Detail, string? PaymentCode,
    int? PaymentRequestId, int? BankTransactionId, int? PaymentIssueId, string? ProjectCode, string ActorName, string ActorRole, string? IpAddress,
    string? CorrelationId);

public sealed record PaymentLogQuery(string? Search, string? Action, DateOnly? From, DateOnly? To, int Page = 1, int PageSize = 25);

public sealed record PaymentLogPage(IReadOnlyList<PaymentLogView> Items, int Total, int Page, int PageSize, IReadOnlyList<string> Actions);

/// <summary>Reads of the payment screens (Admin: logs and the current account; Super Admin: account history).</summary>
public interface IPaymentReadRepository
{
    Task<PaymentAccountsView> GetAccountsAsync(CancellationToken cancellationToken = default);
    Task<PaymentLogPage> SearchLogsAsync(PaymentLogQuery query, CancellationToken cancellationToken = default);
}

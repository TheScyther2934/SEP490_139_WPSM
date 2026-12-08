using Application.Persistence;
using Domain.Rules;

namespace Application.UseCases.Payments;

/// <summary>Encrypts secrets stored in the database with the master key of the configuration (Payments:SecretsKey), shared by every API.</summary>
public interface ISecretProtector
{
    /// <summary>False when no master key is configured: secrets cannot be saved from the screen.</summary>
    bool IsReady { get; }
    string Protect(string plain);
    /// <summary>Null when the value cannot be decrypted (another master key, damaged value).</summary>
    string? Unprotect(string cipher);
}

/// <summary>The SePay token in force: set from the screen (encrypted in the database) or, failing that, from the configuration.</summary>
public sealed record SepayCredentials(string? ApiToken, string? WebhookSecret, string TokenSource, string WebhookSecretSource, bool StoredButUnreadable,
    DateTime? UpdatedAt, string? UpdatedByName);

public interface ISepaySettingsStore
{
    Task<SepayCredentials> GetAsync(CancellationToken cancellationToken = default);
    /// <summary>Stages the encrypted values; null keeps the current one.</summary>
    Task StageAsync(string? apiTokenCipher, string? webhookSecretCipher, int superAdminId, CancellationToken cancellationToken = default);
}

/// <summary>SePay user API. Throws <see cref="SepayUnavailableException"/> when SePay cannot be reached or refuses the token.</summary>
public interface ISepayClient
{
    Task<IReadOnlyList<SepayLinkedAccount>> GetLinkedAccountsAsync(string apiToken, CancellationToken cancellationToken = default);
    /// <summary>Transactions on one account since a time (newest first, at most a few pages): used by the reconciliation.</summary>
    Task<IReadOnlyList<SepayTransaction>> GetTransactionsAsync(string apiToken, string accountNumber, DateTime sinceUtc, CancellationToken cancellationToken = default);
}

public sealed class SepayUnavailableException(string message, bool tokenRejected = false) : Exception(message)
{
    public bool TokenRejected { get; } = tokenRejected;
}

/// <summary>
/// Use case (Admin): set the SePay API token and/or webhook secret. A new token is tried against SePay first and refused if SePay
/// rejects it. Values are encrypted; the log and the emails only show them masked.
/// </summary>
public sealed class SetSepayConnection(ISepaySettingsStore store, ISecretProtector protector, ISepayClient sepay, IPaymentLog log, IPaymentMessages messages,
    IUnitOfWork unitOfWork)
{
    public async Task<IReadOnlyList<SepayLinkedAccount>> HandleAsync(SepayConnectionCommand command, int superAdminId, CancellationToken cancellationToken = default)
    {
        var token = string.IsNullOrWhiteSpace(command.ApiToken) ? null : SepayPolicy.EnsureToken(command.ApiToken);
        var secret = string.IsNullOrWhiteSpace(command.WebhookSecret) ? null : SepayPolicy.EnsureWebhookSecret(command.WebhookSecret);
        if (token is null && secret is null) throw new BusinessRuleException("Hãy nhập token API hoặc khóa bí mật webhook mới.");
        if (!protector.IsReady)
            throw new BusinessRuleException("Máy chủ chưa có khóa mã hóa (Payments__SecretsKey trong .env), chưa thể lưu khóa SePay từ màn hình.");

        IReadOnlyList<SepayLinkedAccount> accounts = [];
        if (token is not null)
        {
            try { accounts = await sepay.GetLinkedAccountsAsync(token, cancellationToken); }
            catch (SepayUnavailableException ex) when (ex.TokenRejected) { throw new BusinessRuleException("SePay từ chối token này. Hãy kiểm tra lại token trên my.sepay.vn."); }
            catch (SepayUnavailableException) { throw new BusinessRuleException("Không kết nối được SePay để kiểm tra token. Hãy thử lại sau."); }
        }

        var before = await store.GetAsync(cancellationToken);
        await store.StageAsync(token is null ? null : protector.Protect(token), secret is null ? null : protector.Protect(secret), superAdminId, cancellationToken);
        var changes = new List<string>();
        if (token is not null) changes.Add($"token API {(before.ApiToken is null ? "(chưa có)" : SepayPolicy.Mask(before.ApiToken))} → {SepayPolicy.Mask(token)}");
        if (secret is not null) changes.Add($"khóa bí mật webhook {(before.WebhookSecret is null ? "(chưa có)" : "••••")} → {SepayPolicy.Mask(secret)}");
        var summary = string.Join("; ", changes);
        log.Write(new PaymentLogEntry(PaymentLogActions.SepayConnectionChanged, $"Đổi kết nối SePay: {summary}",
            Detail: new { token = token is null ? null : SepayPolicy.Mask(token), webhookSecretChanged = secret is not null, linkedAccounts = accounts.Count }));
        await messages.SepayConnectionChangedAsync(summary, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return accounts;
    }
}

/// <summary>Use case (Admin): try the token in force and list the bank accounts SePay watches for it.</summary>
public sealed class TestSepayConnection(ISepaySettingsStore store, ISepayClient sepay)
{
    public async Task<IReadOnlyList<SepayLinkedAccount>> HandleAsync(CancellationToken cancellationToken = default)
    {
        var credentials = await store.GetAsync(cancellationToken);
        if (credentials.ApiToken is null) throw new BusinessRuleException("Chưa có token API của SePay.");
        try { return await sepay.GetLinkedAccountsAsync(credentials.ApiToken, cancellationToken); }
        catch (SepayUnavailableException ex) when (ex.TokenRejected) { throw new BusinessRuleException("SePay từ chối token đang dùng. Hãy nhập token mới."); }
        catch (SepayUnavailableException) { throw new BusinessRuleException("Không kết nối được SePay. Hãy thử lại sau."); }
    }
}

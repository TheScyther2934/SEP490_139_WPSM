using Application.Persistence;
using Domain.Entities;
using Domain.Rules;

namespace Application.UseCases.Payments;

/// <summary>One line of the payment log. The writer adds who (user, role, IP) and when; <see cref="Detail"/> is stored as JSON.</summary>
public sealed record PaymentLogEntry(
    string Action,
    string Message,
    int? PaymentRequestId = null,
    string? PaymentCode = null,
    int? BankTransactionId = null,
    int? PaymentIssueId = null,
    int? ProjectId = null,
    object? Detail = null,
    string? CorrelationId = null);

/// <summary>Append-only payment log. Lines are staged with the use case's other changes and saved in the same transaction.</summary>
public interface IPaymentLog
{
    void Write(PaymentLogEntry entry);
}

/// <summary>Emails about payments, queued in the outbox with the use case's changes.</summary>
public interface IPaymentMessages
{
    /// <summary>Every active Super Admin is told that the receiving bank account changed, and by whom.</summary>
    Task PaymentAccountChangedAsync(string? oldAccount, string newAccount, CancellationToken cancellationToken = default);
    /// <summary>Every active Super Admin is told that the SePay connection (token, webhook secret) changed; values masked.</summary>
    Task SepayConnectionChangedAsync(string summary, CancellationToken cancellationToken = default);
}

public interface IPaymentAccountStore
{
    Task<PaymentAccount?> GetActiveAsync(CancellationToken cancellationToken = default);
    void Add(PaymentAccount account);
}

/// <summary>
/// Use case (Super Admin): set the bank account that receives transfers. The current account is retired (kept for history and for the
/// requests already issued, which carry their own copy) and the new one becomes active. Logged with old and new values; Super Admins are
/// emailed, because a wrong number sends customers' money elsewhere. With a SePay token the account must be one SePay watches for this system
/// (SepayPolicy.EnsureWatched) and the holder name is taken from SePay; without a token it is saved unverified, and the log says so.
/// </summary>
public sealed class SetPaymentAccount(IPaymentAccountStore store, IPaymentLog log, IPaymentMessages messages, ISepaySettingsStore sepaySettings, ISepayClient sepay,
    IUnitOfWork unitOfWork)
{
    public async Task HandleAsync(PaymentAccountCommand command, int superAdminId, CancellationToken cancellationToken = default)
    {
        var bank = PaymentAccountPolicy.EnsureBank(command.BankBin);
        var number = PaymentAccountPolicy.EnsureAccountNumber(command.AccountNumber);
        var holder = PaymentAccountPolicy.EnsureHolder(command.AccountHolder);
        var credentials = await sepaySettings.GetAsync(cancellationToken);
        SepayLinkedAccount? watched = null;
        if (credentials.ApiToken is { } token)
        {
            IReadOnlyList<SepayLinkedAccount> linked;
            try { linked = await sepay.GetLinkedAccountsAsync(token, cancellationToken); }
            catch (SepayUnavailableException ex) when (ex.TokenRejected) { throw new BusinessRuleException("SePay từ chối token đang dùng nên chưa kiểm tra được tài khoản. Hãy cập nhật token ở mục Kết nối SePay."); }
            catch (SepayUnavailableException) { throw new BusinessRuleException("Không kết nối được SePay để kiểm tra tài khoản. Hãy thử lại sau."); }
            watched = SepayPolicy.EnsureWatched(linked, bank.Bin, number);
            holder = PaymentAccountPolicy.EnsureHolder(watched.AccountHolder);
        }
        var current = await store.GetActiveAsync(cancellationToken);
        PaymentAccountPolicy.EnsureChanged(current is not null && current.BankBin == bank.Bin && current.AccountNumber == number && current.AccountHolder == holder);

        var now = DateTime.UtcNow;
        var oldText = current is null ? null : PaymentAccountPolicy.Masked(current.BankName, current.AccountNumber);
        var newText = PaymentAccountPolicy.Masked(bank.ShortName, number);
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        if (current is not null)
        {
            // Saved first: only one account may be active (UQ_PaymentAccounts_Active).
            current.IsActive = false;
            current.UpdatedBy = superAdminId;
            current.UpdatedAt = now;
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        store.Add(new PaymentAccount
        {
            BankBin = bank.Bin,
            BankName = bank.ShortName,
            AccountNumber = number,
            AccountHolder = holder,
            IsActive = true,
            CreatedBy = superAdminId,
            CreatedAt = now,
            ProviderVerifiedAt = watched is null ? null : now
        });
        log.Write(new PaymentLogEntry(PaymentLogActions.BankAccountChanged,
            (oldText is null ? $"Đặt tài khoản nhận tiền: {newText} ({holder})" : $"Đổi tài khoản nhận tiền: {oldText} → {newText} ({holder})")
                + (watched is null ? " — chưa đối chiếu SePay (chưa có token)" : " — đã đối chiếu SePay"),
            Detail: new
            {
                old = current is null ? null : new { current.BankBin, current.BankName, current.AccountNumber, current.AccountHolder },
                @new = new { BankBin = bank.Bin, BankName = bank.ShortName, AccountNumber = number, AccountHolder = holder },
                sepay = watched is null ? "not-verified" : "linked",
                sepayLabel = watched?.Label
            }));
        await messages.PaymentAccountChangedAsync(oldText, $"{newText} ({holder})", cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}

/// <summary>
/// Use case (Super Admin): check the active receiving account against SePay without re-entering it, e.g. one saved before the token was
/// set. The account must be one SePay watches (SepayPolicy.EnsureWatched); the holder name is corrected to SePay's and the check is logged.
/// </summary>
public sealed class VerifyPaymentAccount(IPaymentAccountStore store, ISepaySettingsStore sepaySettings, ISepayClient sepay, IPaymentLog log, IUnitOfWork unitOfWork)
{
    public async Task HandleAsync(CancellationToken cancellationToken = default)
    {
        var account = await store.GetActiveAsync(cancellationToken) ?? throw new BusinessRuleException("Chưa có tài khoản nhận tiền để đối chiếu.");
        var token = (await sepaySettings.GetAsync(cancellationToken)).ApiToken
            ?? throw new BusinessRuleException("Chưa kết nối SePay. Hãy nhập token ở mục Kết nối SePay trước.");
        IReadOnlyList<SepayLinkedAccount> linked;
        try { linked = await sepay.GetLinkedAccountsAsync(token, cancellationToken); }
        catch (SepayUnavailableException ex) when (ex.TokenRejected) { throw new BusinessRuleException("SePay từ chối token đang dùng. Hãy cập nhật token ở mục Kết nối SePay."); }
        catch (SepayUnavailableException) { throw new BusinessRuleException("Không kết nối được SePay. Hãy thử lại sau."); }

        var watched = SepayPolicy.EnsureWatched(linked, account.BankBin, account.AccountNumber);
        var holder = PaymentAccountPolicy.EnsureHolder(watched.AccountHolder);
        var oldHolder = account.AccountHolder;
        account.AccountHolder = holder;
        account.ProviderVerifiedAt = DateTime.UtcNow;
        log.Write(new PaymentLogEntry(PaymentLogActions.BankAccountVerified,
            $"Đối chiếu SePay: {PaymentAccountPolicy.Masked(account.BankName, account.AccountNumber)} đã liên kết"
                + (oldHolder == holder ? "" : $"; tên chủ sửa theo SePay: {oldHolder} → {holder}"),
            Detail: new { account.BankBin, account.AccountNumber, oldHolder, holder, sepayLabel = watched.Label }));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

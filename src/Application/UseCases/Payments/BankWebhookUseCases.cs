using System.Text.Json;
using Domain.Entities;
using Domain.Rules;
using Domain.Services;

namespace Application.UseCases.Payments;

/// <summary>What the webhook call carried that is needed to check it: raw body (signed as is), signature headers, caller address.</summary>
public sealed record WebhookCall(string RawBody, string? Signature, string? Timestamp, string? Authorization, string? IpAddress,
    IReadOnlyList<string>? HeaderNames = null, string? ApiKeyHeader = null);

/// <summary>Accepted = SePay gets {"success": true}; otherwise 401 (bad signature) or 400 (unreadable). TransactionId when a new one was saved.</summary>
public sealed record WebhookResult(bool Accepted, int StatusCode, int? TransactionId, string Reason);

/// <summary>
/// A payment changed (paid, matched, problem, event created): pushed at once (SignalR), no polling. Always to the accountant screens; also
/// to the customer whose account was made before the event (transfer from home) and to the Manager of the contract, when given.
/// </summary>
public sealed record PaymentChange(int? ContractDraftId, string? PaymentCode, string Status, string Message, int? CustomerUserId = null, int? ManagerId = null);

public interface IPaymentNotifier
{
    Task PaymentChangedAsync(PaymentChange change, CancellationToken cancellationToken = default);
}

public interface IBankTransactionStore
{
    Task<bool> ExistsAsync(string provider, string providerTransactionId, CancellationToken cancellationToken = default);
    void Add(BankTransaction transaction);
    void Add(PaymentIssue issue);
    Task<BankTransaction?> GetAsync(int id, CancellationToken cancellationToken = default);
    /// <summary>The request with this transfer code, tracked, with its draft; null when none.</summary>
    Task<PaymentRequest?> GetRequestByCodeAsync(string code, CancellationToken cancellationToken = default);
    /// <summary>Accounts money may arrive on: the active one and those copied on requests of the last 60 days.</summary>
    Task<IReadOnlyList<string>> GetReceivingAccountNumbersAsync(CancellationToken cancellationToken = default);
    Task<string> GetPaymentCodePrefixAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Use case (SePay webhook): check the call (HMAC-SHA256 signature and time, or the API key), read the transaction, save it exactly as
/// received unless already saved (SePay retries up to 8 times with the same id), log it. Matching is a separate step, so a matching
/// failure never makes SePay retry a transaction that is already stored. A rejected call is logged with its body.
/// </summary>
public sealed class ReceiveSepayWebhook(IBankTransactionStore store, ISepaySettingsStore settings, IPaymentLog log, IUnitOfWork unitOfWork)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString };

    private sealed record Payload(JsonElement Id, string? Gateway, string? TransactionDate, string? AccountNumber, string? SubAccount, string? Code, string? Content,
        string? TransferType, decimal TransferAmount, decimal? Accumulated, string? ReferenceCode, string? Description);

    public async Task<WebhookResult> HandleAsync(WebhookCall call, string correlationId, CancellationToken cancellationToken = default)
    {
        var secret = (await settings.GetAsync(cancellationToken)).WebhookSecret;
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        // API key accepted in Authorization ("Apikey …") or in an X-API-Key style header, as webhook providers differ.
        var valid = secret is not null && (SepayPolicy.IsValidHmac(secret, call.Timestamp, call.RawBody, call.Signature, now)
            || SepayPolicy.IsValidApiKey(secret, call.Authorization) || SepayPolicy.IsValidApiKey(secret, call.ApiKeyHeader is null ? null : $"Apikey {call.ApiKeyHeader}"));
        if (!valid)
        {
            var reason = secret is null ? "chưa cấu hình khóa bí mật webhook" : "sai chữ ký hoặc quá thời gian cho phép";
            log.Write(new PaymentLogEntry(PaymentLogActions.WebhookRejected, $"Từ chối webhook SePay: {reason} (IP {call.IpAddress ?? "?"})",
                Detail: new
                {
                    reason, call.IpAddress,
                    // What came, never the secret values: enough to see which authentication SePay used and why it failed.
                    headers = call.HeaderNames,
                    authorizationScheme = call.Authorization?.Split(' ', 2)[0],
                    hasSignature = !string.IsNullOrEmpty(call.Signature),
                    signatureFormat = string.IsNullOrEmpty(call.Signature) ? null : call.Signature.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase) ? "sha256=hex" : $"other (length {call.Signature.Length})",
                    timestampSkewSeconds = long.TryParse(call.Timestamp, out var ts) ? now - ts : (long?)null,
                    body = Truncate(call.RawBody, 2000)
                }, CorrelationId: correlationId));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return new WebhookResult(false, 401, null, reason);
        }

        Payload? payload;
        try { payload = JsonSerializer.Deserialize<Payload>(call.RawBody, Json); }
        catch (JsonException) { payload = null; }
        var providerId = payload?.Id.ValueKind switch { JsonValueKind.Number => payload.Id.GetRawText(), JsonValueKind.String => payload.Id.GetString(), _ => null };
        if (payload is null || string.IsNullOrWhiteSpace(providerId) || payload.TransferAmount <= 0 || string.IsNullOrWhiteSpace(payload.AccountNumber))
        {
            log.Write(new PaymentLogEntry(PaymentLogActions.WebhookRejected, "Từ chối webhook SePay: dữ liệu không đọc được",
                Detail: new { call.IpAddress, body = Truncate(call.RawBody, 2000) }, CorrelationId: correlationId));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return new WebhookResult(false, 400, null, "dữ liệu không đọc được");
        }

        if (await store.ExistsAsync(SepayPolicy.Provider, providerId, cancellationToken))
        {
            log.Write(new PaymentLogEntry(PaymentLogActions.WebhookDuplicate, $"Webhook SePay gửi lại giao dịch {providerId}: đã có, không ghi thêm",
                Detail: new { providerId }, CorrelationId: correlationId));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return new WebhookResult(true, 200, null, "trùng");
        }

        var transaction = new BankTransaction
        {
            Provider = SepayPolicy.Provider,
            ProviderTransactionId = providerId,
            Source = BankTransactionSource.Webhook,
            Gateway = Truncate(payload.Gateway, 50),
            TransactionDate = SepayPolicy.TransactionDateUtc(payload.TransactionDate) ?? DateTime.UtcNow,
            AccountNumber = Truncate(payload.AccountNumber, 30)!,
            SubAccount = Truncate(payload.SubAccount, 50),
            Code = Truncate(payload.Code, 50),
            Content = Truncate(payload.Content, 500),
            Description = Truncate(payload.Description, 1000),
            TransferType = payload.TransferType?.Trim().ToLowerInvariant() == "out" ? "out" : "in",
            Amount = payload.TransferAmount,
            Accumulated = payload.Accumulated,
            ReferenceCode = Truncate(payload.ReferenceCode, 100),
            RawPayload = call.RawBody,
            ReceivedAt = DateTime.UtcNow,
            MatchStatus = BankMatchStatus.Pending
        };
        store.Add(transaction);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        log.Write(new PaymentLogEntry(PaymentLogActions.WebhookReceived,
            $"SePay báo {(transaction.TransferType == "in" ? "tiền vào" : "tiền ra")} {EventStageRules.Vnd(transaction.Amount)}, nội dung \"{transaction.Content}\"",
            BankTransactionId: transaction.BankTransactionId,
            Detail: new { providerId, transaction.Gateway, transaction.AccountNumber, transaction.ReferenceCode, call.IpAddress }, CorrelationId: correlationId));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new WebhookResult(true, 200, transaction.BankTransactionId, "đã lưu");
    }

    private static string? Truncate(string? value, int max) => value is null ? null : value.Length > max ? value[..max] : value;
}

/// <summary>What a match paid: a deposit (the caller may create its event) or a settlement request (the caller completes the settlement).</summary>
public sealed record MatchResult(int? PaidDraftId, int? PaidSettlementRequestId)
{
    public static readonly MatchResult None = new(null, null);
}

/// <summary>
/// Use case: match a saved bank transaction to a payment request by its transfer code. Only the safe case is automatic: money in, on a
/// receiving account, exactly one code, an open (sent) deposit or settlement request, at least its amount. Then the request is paid (bank verified); any
/// excess is flagged for refund. Everything else becomes a payment issue with the transaction attached (no partial payments, no guessing).
/// A request confirmed by hand earlier is verified when its money arrives.
/// </summary>
public sealed class MatchBankTransaction(IBankTransactionStore store, IPaymentLog log, IPaymentNotifier notifier, IUnitOfWork unitOfWork)
{
    /// <summary>Returns the deposit or settlement request that just became paid, otherwise <see cref="MatchResult.None"/>.</summary>
    public async Task<MatchResult> HandleAsync(int transactionId, string? correlationId = null, CancellationToken cancellationToken = default)
    {
        var tx = await store.GetAsync(transactionId, cancellationToken);
        if (tx is null || tx.MatchStatus != BankMatchStatus.Pending) return MatchResult.None;
        var now = DateTime.UtcNow;
        var amount = EventStageRules.Vnd(tx.Amount);

        if (tx.TransferType != "in" || !(await store.GetReceivingAccountNumbersAsync(cancellationToken)).Contains(tx.AccountNumber))
        {
            tx.MatchStatus = BankMatchStatus.Ignored;
            tx.MatchNote = tx.TransferType != "in" ? "Tiền ra" : "Không phải tài khoản nhận tiền của hệ thống";
            log.Write(new PaymentLogEntry(PaymentLogActions.TransactionIgnored, $"Bỏ qua giao dịch {amount}: {tx.MatchNote}", BankTransactionId: tx.BankTransactionId, CorrelationId: correlationId));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return MatchResult.None;
        }

        var prefix = await store.GetPaymentCodePrefixAsync(cancellationToken);
        var codes = PaymentCodePolicy.FindAll($"{tx.Content} {tx.Code}", prefix);
        if (codes.Count != 1)
        {
            await Unmatched(tx, null, PaymentIssueKinds.UnmatchedTransfer, PaymentIssueSeverity.Normal,
                codes.Count == 0 ? $"Tiền vào {amount} không có mã phiếu trong nội dung" : $"Tiền vào {amount} có nhiều mã phiếu: {string.Join(", ", codes)}",
                $"Nội dung chuyển khoản: \"{tx.Content}\". Kế toán kiểm tra và gán tay vào phiếu đúng, hoặc hoàn tiền.", correlationId, cancellationToken);
            return MatchResult.None;
        }

        var request = await store.GetRequestByCodeAsync(codes[0], cancellationToken);
        if (request is null)
        {
            await Unmatched(tx, null, PaymentIssueKinds.UnmatchedTransfer, PaymentIssueSeverity.Normal, $"Tiền vào {amount} với mã {codes[0]} không có phiếu nào",
                $"Có thể khách gõ sai mã. Nội dung: \"{tx.Content}\".", correlationId, cancellationToken);
            return MatchResult.None;
        }

        var label = $"phiếu {request.Code}";
        if (request.Status == PaymentRequestStatus.Paid && request.BankVerification == BankVerification.AwaitingBank && request.PaidMethod == PaymentMethods.Bank)
        {
            // Confirmed by hand earlier: the bank now proves it.
            if (tx.Amount == request.Amount)
            {
                request.BankVerification = BankVerification.Verified;
                Matched(tx, request, now, "Khớp khoản đã xác nhận tay");
                log.Write(new PaymentLogEntry(PaymentLogActions.TransactionMatched, $"SePay xác nhận khoản đã xác nhận tay {amount} cho {label}", request.PaymentRequestId,
                    request.Code, tx.BankTransactionId, ProjectId: request.ProjectId, CorrelationId: correlationId));
                await unitOfWork.SaveChangesAsync(cancellationToken);
                await notifier.PaymentChangedAsync(new PaymentChange(request.ContractDraftId, request.Code, request.Status, $"SePay đã xác nhận {amount} cho {label}"), cancellationToken);
                return MatchResult.None;
            }
            await Unmatched(tx, request, PaymentIssueKinds.AmountMismatch, PaymentIssueSeverity.Critical, $"Số tiền về {amount} khác số đã xác nhận tay cho {label}",
                $"Đã xác nhận tay {EventStageRules.Vnd(request.Amount)} nhưng SePay báo {amount}.", correlationId, cancellationToken);
            return MatchResult.None;
        }
        if (request.Status == PaymentRequestStatus.Paid)
        {
            await Unmatched(tx, request, PaymentIssueKinds.DoublePayment, PaymentIssueSeverity.Normal, $"{label} đã thanh toán, khách chuyển thêm {amount}",
                "Khách chuyển trùng hoặc đã trả bằng tiền mặt rồi. Cần hoàn tiền cho khách.", correlationId, cancellationToken);
            return MatchResult.None;
        }
        if (request.Status == PaymentRequestStatus.Cancelled)
        {
            await Unmatched(tx, request, request.CancelKind == CancelKinds.Expired ? PaymentIssueKinds.PaidAfterHold : PaymentIssueKinds.PaidAfterCancel,
                PaymentIssueSeverity.Critical, $"Tiền vào {amount} cho {label} đã hủy",
                $"Phiếu đã hủy ({request.CancelReason}). Kiểm tra sảnh còn trống để lập lại hợp đồng, hoặc hoàn tiền.", correlationId, cancellationToken);
            return MatchResult.None;
        }
        if (request.Status != PaymentRequestStatus.Issued)
        {
            // A settlement draft the Accountant has not approved yet: the customer cannot know the code, but keep the money visible.
            await Unmatched(tx, request, PaymentIssueKinds.UnmatchedTransfer, PaymentIssueSeverity.Normal, $"Tiền vào {amount} cho {label} chưa được duyệt",
                "Phiếu chưa được kế toán duyệt gửi khách nên không tự khớp. Kế toán duyệt phiếu rồi gán giao dịch, hoặc hoàn tiền.", correlationId, cancellationToken);
            return MatchResult.None;
        }
        if (tx.Amount < request.Amount)
        {
            await Unmatched(tx, request, PaymentIssueKinds.Underpaid, PaymentIssueSeverity.Normal, $"Khách chuyển thiếu cho {label}: {amount} / {EventStageRules.Vnd(request.Amount)}",
                "Không nhận trả nhiều lần: liên hệ khách để chuyển đủ (Kế toán xử lý phần đã nhận) hoặc hoàn tiền.", correlationId, cancellationToken);
            return MatchResult.None;
        }

        request.Status = PaymentRequestStatus.Paid;
        request.PaidMethod = PaymentMethods.Bank;
        request.ReceivedAmount = tx.Amount;
        request.PaidAt = tx.TransactionDate;
        request.BankVerification = BankVerification.Verified;
        Matched(tx, request, now, "Khớp tự động theo mã phiếu");
        log.Write(new PaymentLogEntry(PaymentLogActions.TransactionMatched, $"Khớp tự động {amount} vào {label}", request.PaymentRequestId, request.Code, tx.BankTransactionId,
            ProjectId: request.ProjectId, CorrelationId: correlationId));
        if (request.Kind == PaymentKinds.Settlement)
        {
            FlagOverpaid(tx, request, amount, label, now, correlationId);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await notifier.PaymentChangedAsync(new PaymentChange(null, request.Code, request.Status, $"Đã nhận {amount} cho {label}."), cancellationToken);
            return new MatchResult(null, request.PaymentRequestId);
        }
        // Transfer from home: the signed contract was stored at issue, the event is created right after (ConvertPaidDeposit).
        var fromHome = request.ContractDraft?.PaymentOption == DepositOptions.LaterTransfer;
        log.Write(new PaymentLogEntry(PaymentLogActions.Paid,
            fromHome ? $"{label} đã thanh toán qua chuyển khoản (SePay xác nhận); tạo sự kiện tự động" : $"{label} đã thanh toán qua chuyển khoản (SePay xác nhận); chờ ảnh hợp đồng đã ký để tạo sự kiện",
            request.PaymentRequestId, request.Code, tx.BankTransactionId, CorrelationId: correlationId));
        FlagOverpaid(tx, request, amount, label, now, correlationId);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await notifier.PaymentChangedAsync(new PaymentChange(request.ContractDraftId, request.Code, request.Status,
            fromHome ? $"Đã nhận {amount} cho {label}." : $"Đã nhận {amount} cho {label}. Tải ảnh hợp đồng đã ký để tạo sự kiện.",
            request.ContractDraft?.CustomerUserId, request.ContractDraft?.ManagerId), cancellationToken);
        return new MatchResult(request.ContractDraftId, null);
    }

    /// <summary>More than asked: the request is paid, the excess is flagged for a refund (recorded by hand with its proof).</summary>
    private void FlagOverpaid(BankTransaction tx, PaymentRequest request, string amount, string label, DateTime now, string? correlationId)
    {
        if (tx.Amount <= request.Amount) return;
        request.OverpaidAmount = tx.Amount - request.Amount;
        request.RefundStatus = RefundStatus.Pending;
        var extra = EventStageRules.Vnd(request.OverpaidAmount);
        store.Add(Issue(PaymentIssueKinds.Overpaid, PaymentIssueSeverity.Normal, $"Khách chuyển thừa {extra} cho {label}",
            $"Nhận {amount}, phiếu {EventStageRules.Vnd(request.Amount)}. Phải hoàn {extra} cho khách.", tx, request, request.OverpaidAmount, now));
        log.Write(new PaymentLogEntry(PaymentLogActions.OverpaidFlagged, $"Thừa {extra} cho {label}, chờ hoàn tiền", request.PaymentRequestId, request.Code, tx.BankTransactionId,
            ProjectId: request.ProjectId, CorrelationId: correlationId));
    }

    private static void Matched(BankTransaction tx, PaymentRequest request, DateTime now, string note)
    {
        tx.MatchStatus = BankMatchStatus.Matched;
        tx.PaymentRequestId = request.PaymentRequestId;
        tx.MatchedAt = now;
        tx.MatchNote = note;
    }

    private static PaymentIssue Issue(string kind, string severity, string title, string detail, BankTransaction tx, PaymentRequest? request, decimal amount, DateTime now) => new()
    {
        Kind = kind,
        Severity = severity,
        Status = PaymentIssueStatus.Open,
        Title = title.Length > 200 ? title[..200] : title,
        Detail = detail.Length > 2000 ? detail[..2000] : detail,
        BankTransactionId = tx.BankTransactionId,
        PaymentRequestId = request?.PaymentRequestId,
        ProjectId = request?.ProjectId,
        Amount = amount,
        OpenedAt = now
    };

    private async Task Unmatched(BankTransaction tx, PaymentRequest? request, string kind, string severity, string title, string detail, string? correlationId,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        tx.MatchStatus = BankMatchStatus.Unmatched;
        tx.PaymentRequestId = null;
        tx.MatchNote = title.Length > 500 ? title[..500] : title;
        var issue = Issue(kind, severity, title, detail, tx, request, tx.Amount, now);
        store.Add(issue);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        log.Write(new PaymentLogEntry(PaymentLogActions.TransactionUnmatched, title, request?.PaymentRequestId, request?.Code, tx.BankTransactionId, issue.PaymentIssueId,
            request?.ProjectId, new { kind, severity, detail }, correlationId));
        log.Write(new PaymentLogEntry(PaymentLogActions.IssueOpened, $"Mở vấn đề thanh toán: {title}", request?.PaymentRequestId, request?.Code, tx.BankTransactionId,
            issue.PaymentIssueId, request?.ProjectId, CorrelationId: correlationId));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await notifier.PaymentChangedAsync(new PaymentChange(request?.ContractDraftId, request?.Code, "Issue", title), cancellationToken);
    }
}

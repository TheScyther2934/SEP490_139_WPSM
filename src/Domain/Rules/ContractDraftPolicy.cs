namespace Domain.Rules;

public static class ContractDraftStatus
{
    /// <summary>Being prepared: editable, holds nothing.</summary>
    public const string Draft = "Draft";
    /// <summary>Deposit request issued: content locked, hall slot held until HoldUntil.</summary>
    public const string Issued = "Issued";
    /// <summary>Deposit paid: the event exists (ProjectId).</summary>
    public const string Converted = "Converted";
    public const string Cancelled = "Cancelled";
    public static readonly IReadOnlyList<string> All = [Draft, Issued, Converted, Cancelled];

    public static string Label(string status) => status switch
    {
        Draft => "Nháp",
        Issued => "Chờ cọc",
        Converted => "Đã cọc",
        Cancelled => "Đã hủy",
        _ => status
    };
}

/// <summary>How the customer pays the deposit, chosen by the accountant when issuing the request.</summary>
public static class DepositOptions
{
    /// <summary>Cash at the accountant's counter: the hall is held until the end of the day.</summary>
    public const string Cash = "Cash";
    /// <summary>Transfer at the counter (QR on the accountant's screen): held until the end of the day.</summary>
    public const string CounterTransfer = "CounterTransfer";
    /// <summary>Transfer from home: held for the policy's DepositTransferDays; the signed contract is stored and the customer account
    /// created at issue, the event is created by itself when SePay reports the money.</summary>
    public const string LaterTransfer = "LaterTransfer";
    public static readonly IReadOnlyList<string> All = [Cash, CounterTransfer, LaterTransfer];

    public static string Label(string? option) => option switch
    {
        Cash => "Tiền mặt tại quầy",
        CounterTransfer => "Chuyển khoản tại quầy",
        LaterTransfer => "Về nhà chuyển khoản",
        _ => "—"
    };
}

/// <summary>
/// The contract before its deposit (accountant): edit while a draft, issue the deposit request with a way to pay, change that way while no
/// money arrived, confirm the payment (cash collected or transfer checked, with the photo of the signed contract), cancel. An expired hold
/// gets a grace period, because transfers between banks can arrive late. Pure functions.
/// </summary>
public static class ContractDraftPolicy
{
    public static readonly TimeSpan Grace = TimeSpan.FromHours(2);
    /// <summary>The customer transferring from home is reminded once when less than this is left.</summary>
    public static readonly TimeSpan ReminderBefore = TimeSpan.FromHours(24);

    public static string ParseOption(string? option) =>
        DepositOptions.All.FirstOrDefault(o => string.Equals(o, option?.Trim(), StringComparison.OrdinalIgnoreCase))
        ?? throw new BusinessRuleException("Hãy chọn cách đặt cọc: tiền mặt tại quầy, chuyển khoản tại quầy hoặc về nhà chuyển khoản.");

    /// <summary>
    /// End of the hall hold, counted from the issue time. At the counter: the end of that Vietnam day. From home: <paramref name="transferDays"/>
    /// later, but never past the start of the lock period (LockDays before the event), so the deposit always arrives before services lock.
    /// </summary>
    public static DateTime HoldUntil(string option, DateTime issuedAtUtc, int transferDays, DateOnly eventDate, int lockDays)
    {
        var issueDayVn = DateOnly.FromDateTime(Services.VietnamTime.ConvertUtcToVietnam(issuedAtUtc));
        var endOfIssueDay = Services.VietnamTime.ConvertVietnamToUtc(issueDayVn.AddDays(1), TimeOnly.MinValue);
        if (option != DepositOptions.LaterTransfer) return endOfIssueDay;
        var lockStart = Services.VietnamTime.ConvertVietnamToUtc(eventDate.AddDays(-lockDays), TimeOnly.MinValue);
        var wanted = issuedAtUtc.AddDays(transferDays);
        return wanted < lockStart ? wanted : lockStart > endOfIssueDay ? lockStart : endOfIssueDay;
    }

    /// <summary>The customer transferring from home and not reminded yet, with less than a day left.</summary>
    public static bool NeedsReminder(string? option, DateTime? holdUntil, DateTime? remindedAt, DateTime nowUtc) =>
        option == DepositOptions.LaterTransfer && remindedAt is null && holdUntil is { } hold && hold > nowUtc && hold - nowUtc <= ReminderBefore;

    /// <summary>The way to pay changes only on an issued request still waiting for its money, with a reason, before the new hold is over.</summary>
    public static string EnsureCanChangeOption(string status, bool moneyArrived, string current, string wanted, string? reason, DateTime newHoldUntil, DateTime nowUtc)
    {
        if (status != ContractDraftStatus.Issued) throw new BusinessRuleException("Chỉ đổi được cách đặt cọc khi phiếu cọc đang chờ thanh toán.");
        if (moneyArrived) throw new BusinessRuleException("Tiền cọc đã về nên không đổi cách đặt cọc được nữa.");
        if (current == wanted) throw new BusinessRuleException("Phiếu cọc đang dùng cách này rồi.");
        var clean = reason?.Trim() ?? "";
        if (clean.Length is < 5 or > 500) throw new BusinessRuleException("Hãy ghi lý do đổi cách đặt cọc (5 đến 500 ký tự).");
        if (newHoldUntil <= nowUtc)
            throw new BusinessRuleException("Theo cách mới, hạn giữ sảnh (tính từ lúc tạo phiếu) đã qua. Hãy hủy phiếu và lập hợp đồng mới.");
        return clean;
    }

    /// <summary>Transfer from home needs the signed contract at issue: the event is created without the accountant once the money arrives.</summary>
    public static void EnsureSignedContractForLaterTransfer(string option, bool hasSignedContract)
    {
        if (option == DepositOptions.LaterTransfer && !hasSignedContract)
            throw new BusinessRuleException("Khách về nhà chuyển khoản: hãy tải ảnh hợp đồng khách đã ký ngay khi tạo phiếu.");
    }

    /// <summary>Past the hold and its grace period: the request is cancelled and the slot freed.</summary>
    public static bool IsExpired(DateTime? holdUntil, DateTime nowUtc) => holdUntil is { } hold && nowUtc > hold + Grace;

    public static void EnsureEditable(string status)
    {
        if (status != ContractDraftStatus.Draft)
            throw new BusinessRuleException(status == ContractDraftStatus.Issued
                ? "Đã tạo phiếu cọc nên hợp đồng bị khóa. Muốn sửa, hãy hủy phiếu rồi lập hợp đồng mới."
                : "Hợp đồng này không còn sửa được.");
    }

    public static void EnsureCanIssue(string status, bool hasReceivingAccount)
    {
        EnsureEditable(status);
        if (!hasReceivingAccount) throw new BusinessRuleException("Chưa có tài khoản nhận tiền. Super Admin cần đặt tài khoản nhận tiền trước khi tạo phiếu cọc.");
    }

    public static void EnsureSlotFree(bool takenByEvent, bool heldByAnotherRequest)
    {
        if (takenByEvent) throw new BusinessRuleException("Ca sảnh này đã có sự kiện. Hãy chọn ngày, ca hoặc sảnh khác.");
        if (heldByAnotherRequest) throw new BusinessRuleException("Ca sảnh này đang được giữ cho một phiếu cọc khác.");
    }

    /// <summary>Payment confirmed only on an issued request whose hold (with grace) has not run out, with the signed contract photo.</summary>
    public static void EnsureCanConfirm(string status, DateTime? holdUntil, DateTime nowUtc, bool hasSignedContract)
    {
        if (status != ContractDraftStatus.Issued)
            throw new BusinessRuleException(status == ContractDraftStatus.Converted ? "Phiếu cọc này đã được xác nhận." : "Hợp đồng chưa tạo phiếu cọc hoặc đã hủy.");
        if (IsExpired(holdUntil, nowUtc))
            throw new BusinessRuleException("Phiếu cọc đã hết hạn giữ sảnh. Nếu khách đã trả tiền, hãy ghi vào Vấn đề thanh toán và lập hợp đồng mới.");
        if (!hasSignedContract) throw new BusinessRuleException("Hãy tải lên ảnh hợp đồng khách đã ký.");
    }

    public static string EnsureCancelReason(string status, string? reason)
    {
        if (status is ContractDraftStatus.Converted or ContractDraftStatus.Cancelled)
            throw new BusinessRuleException(status == ContractDraftStatus.Converted ? "Đã cọc thì không hủy ở đây được (hủy sự kiện ở màn sự kiện)." : "Hợp đồng đã hủy.");
        var clean = reason?.Trim() ?? "";
        if (clean.Length is < 5 or > 500) throw new BusinessRuleException("Hãy ghi lý do hủy (5 đến 500 ký tự).");
        return clean;
    }

    public static void EnsureManager(bool isActiveManager)
    {
        if (!isActiveManager) throw new BusinessRuleException("Hãy chọn một quản lý đang hoạt động để điều hành sự kiện.");
    }
}

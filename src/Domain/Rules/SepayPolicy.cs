namespace Domain.Rules;

/// <summary>A bank account linked to the SePay company of the configured token (GET /v2/bank-accounts).</summary>
public sealed record SepayLinkedAccount(string BankBin, string BankShortName, string AccountNumber, string AccountHolder, bool Active, string? Label);

/// <summary>
/// SePay connection (Super Admin): API token and webhook secret, and the rule that money can only be received on an account SePay watches.
/// A bank account linked to another SePay company is invisible to the token, and its transfers would be reported to that company's webhook,
/// never to this system, so it is refused. Pure functions.
/// </summary>
public static class SepayPolicy
{
    public const string Provider = "SePay";

    public static string EnsureToken(string? token)
    {
        var value = (token ?? "").Trim();
        if (value.Length is < 20 or > 200 || value.Any(c => !char.IsAsciiLetterOrDigit(c)))
            throw new BusinessRuleException("Token API của SePay gồm 20 đến 200 chữ cái và chữ số (lấy ở my.sepay.vn > Cấu hình công ty > API Access).");
        return value;
    }

    public static string EnsureWebhookSecret(string? secret)
    {
        var value = (secret ?? "").Trim();
        if (value.Length is < 8 or > 200 || value.Any(char.IsWhiteSpace))
            throw new BusinessRuleException("Khóa bí mật webhook cần 8 đến 200 ký tự, không có dấu cách.");
        return value;
    }

    /// <summary>"3DQV••••DAMW": how a secret is shown and logged; never the whole value.</summary>
    public static string Mask(string? secret) =>
        string.IsNullOrEmpty(secret) ? "" : secret.Length <= 8 ? new string('•', secret.Length) : $"{secret[..4]}••••{secret[^4..]}";

    /// <summary>Webhook calls older (or newer) than this are refused: a captured call cannot be replayed later.</summary>
    public const int MaxClockSkewSeconds = 300;

    /// <summary>
    /// HMAC-SHA256 webhook check (SePay "HMAC-SHA256" authentication): X-SePay-Signature = "sha256=" + hex(HMAC(secret, "{timestamp}.{raw body}")),
    /// X-SePay-Timestamp = Unix seconds within <see cref="MaxClockSkewSeconds"/>. Compared in fixed time.
    /// </summary>
    public static bool IsValidHmac(string secret, string? timestamp, string rawBody, string? signatureHeader, long nowUnixSeconds)
    {
        if (string.IsNullOrEmpty(secret) || !long.TryParse(timestamp, out var ts) || Math.Abs(nowUnixSeconds - ts) > MaxClockSkewSeconds) return false;
        var given = (signatureHeader ?? "").Trim();
        if (given.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase)) given = given[7..];
        var key = System.Text.Encoding.UTF8.GetBytes(secret);
        var expected = Convert.ToHexString(System.Security.Cryptography.HMACSHA256.HashData(key, System.Text.Encoding.UTF8.GetBytes($"{ts}.{rawBody}")));
        return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.ASCII.GetBytes(expected.ToLowerInvariant()), System.Text.Encoding.ASCII.GetBytes(given.ToLowerInvariant()));
    }

    /// <summary>SePay "API Key" authentication: Authorization: Apikey {secret}. Accepted as a fallback when the webhook was set up that way.</summary>
    public static bool IsValidApiKey(string secret, string? authorization)
    {
        var value = (authorization ?? "").Trim();
        if (string.IsNullOrEmpty(secret) || !value.StartsWith("Apikey ", StringComparison.OrdinalIgnoreCase)) return false;
        return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.UTF8.GetBytes(value[7..].Trim()), System.Text.Encoding.UTF8.GetBytes(secret));
    }

    /// <summary>"2024-07-02 11:08:33" (bank time, Vietnam) to UTC; null when unreadable.</summary>
    public static DateTime? TransactionDateUtc(string? value) =>
        DateTime.TryParseExact(value?.Trim(), "yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var local)
            ? Services.VietnamTime.ConvertVietnamToUtc(local)
            : null;

    /// <summary>The linked, active SePay account with this bank and number, or a refusal that says what to do.</summary>
    public static SepayLinkedAccount EnsureWatched(IReadOnlyList<SepayLinkedAccount> linked, string bankBin, string accountNumber)
    {
        var match = linked.FirstOrDefault(a => a.BankBin == bankBin && string.Equals(a.AccountNumber, accountNumber, StringComparison.OrdinalIgnoreCase));
        if (match is null)
            throw new BusinessRuleException("Tài khoản này chưa liên kết với SePay của hệ thống. Khách chuyển vào đây hệ thống sẽ không biết tiền đã về. "
                + "Hãy liên kết tài khoản trên my.sepay.vn (cùng công ty với token) trước.");
        if (!match.Active) throw new BusinessRuleException("Tài khoản này đang bị tắt trên SePay. Hãy bật lại trên my.sepay.vn trước.");
        return match;
    }
}

using System.Text;
using System.Text.RegularExpressions;
using Domain.Services;

namespace Domain.Rules;

/// <summary>
/// Transfer content of a payment request, matching the SePay "payment code structure": a 2-5 letter prefix (MSK by default)
/// followed by exactly 14 letters/digits. The 14 characters are: DC (deposit) or TT (settlement), an 8-digit serial and a 4-character
/// random check, e.g. MSKDC00000123K7PQ. The check makes a mistyped code match nothing instead of another request. Pure functions.
/// </summary>
public static partial class PaymentCodePolicy
{
    public const string DefaultPrefix = "MSK";
    public const string DepositTag = "DC";
    public const string SettlementTag = "TT";
    public const int SerialLength = 8;
    public const int CheckLength = 4;
    public const int SuffixLength = 14;
    public const long MaxSerial = 99_999_999;

    /// <summary>Characters of the check part: no 0/O or 1/I, which customers confuse when typing.</summary>
    public const string CheckAlphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";

    public static string EnsurePrefix(string? prefix)
    {
        var value = (prefix ?? "").Trim().ToUpperInvariant();
        if (!PrefixPattern().IsMatch(value)) throw new BusinessRuleException("Tiền tố mã thanh toán phải gồm 2 đến 5 chữ cái không dấu (ví dụ MSK).");
        return value;
    }

    public static string Tag(string kind) => kind switch
    {
        PaymentKinds.Deposit => DepositTag,
        PaymentKinds.Settlement => SettlementTag,
        _ => throw new BusinessRuleException("Loại phiếu thanh toán không hợp lệ.")
    };

    public static string KindOf(string tag) => tag switch
    {
        DepositTag => PaymentKinds.Deposit,
        SettlementTag => PaymentKinds.Settlement,
        _ => throw new BusinessRuleException("Mã thanh toán không hợp lệ.")
    };

    /// <summary>A random check from <paramref name="nextIndex"/> (returns 0..alphabet length - 1).</summary>
    public static string NewCheck(Func<int, int> nextIndex)
    {
        var chars = new char[CheckLength];
        for (var i = 0; i < CheckLength; i++) chars[i] = CheckAlphabet[nextIndex(CheckAlphabet.Length)];
        return new string(chars);
    }

    public static string Create(string prefix, string kind, long serial, string check)
    {
        if (serial is < 1 or > MaxSerial) throw new BusinessRuleException("Đã hết số thứ tự mã thanh toán.");
        if (check.Length != CheckLength || check.Any(c => !CheckAlphabet.Contains(c))) throw new BusinessRuleException("Mã kiểm tra không hợp lệ.");
        return EnsurePrefix(prefix) + Tag(kind) + serial.ToString("D" + SerialLength) + check;
    }

    /// <summary>
    /// Every distinct code of <paramref name="prefix"/> in a bank transfer content. Banks add their own text, dots, spaces, lower case
    /// ("MBVCB.3321.mskdc 00000123 k7pq.CT tu..."), so the content is upper-cased and stripped of everything but letters and digits first.
    /// More than one code means the transfer cannot be matched automatically.
    /// </summary>
    public static IReadOnlyList<string> FindAll(string? content, string prefix)
    {
        if (string.IsNullOrWhiteSpace(content)) return [];
        var normalized = new StringBuilder(content.Length);
        foreach (var c in content.ToUpperInvariant())
            if (c is >= 'A' and <= 'Z' or >= '0' and <= '9') normalized.Append(c);
        var pattern = new Regex(EnsurePrefix(prefix) + "(?:DC|TT)[0-9]{8}[A-Z0-9]{4}", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        return pattern.Matches(normalized.ToString()).Select(m => m.Value).Distinct().ToList();
    }

    public static bool IsValid(string? code) => code is not null && CodePattern().IsMatch(code);

    [GeneratedRegex("^[A-Z]{2,5}$")]
    private static partial Regex PrefixPattern();

    [GeneratedRegex("^[A-Z]{2,5}(DC|TT)[0-9]{8}[A-Z0-9]{4}$")]
    private static partial Regex CodePattern();
}

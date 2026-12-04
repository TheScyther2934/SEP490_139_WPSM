using System.Globalization;
using System.Text;

namespace Domain.Rules;

/// <summary>A bank of the NAPAS directory: the 6-digit BIN, and <paramref name="SepayName"/> the bank parameter of the SePay QR image (qr.sepay.vn/banks.json).</summary>
public sealed record BankInfo(string Bin, string ShortName, string Name, string SepayName);

/// <summary>
/// The bank account that receives transfers (Super Admin only). Banks come from a fixed directory so the BIN in the QR is never typed by
/// hand (only banks SePay supports: Nam A Bank and SHB are marked unsupported in qr.sepay.vn/banks.json); the account number is digits/letters; the holder name is stored upper case without diacritics, as banks show it.
/// </summary>
public static class PaymentAccountPolicy
{
    public static readonly IReadOnlyList<BankInfo> Banks =
    [
        new("970436", "Vietcombank", "Ngân hàng TMCP Ngoại thương Việt Nam", "Vietcombank"),
        new("970415", "VietinBank", "Ngân hàng TMCP Công thương Việt Nam", "VietinBank"),
        new("970418", "BIDV", "Ngân hàng TMCP Đầu tư và Phát triển Việt Nam", "BIDV"),
        new("970405", "Agribank", "Ngân hàng Nông nghiệp và Phát triển Nông thôn Việt Nam", "Agribank"),
        new("970422", "MB Bank", "Ngân hàng TMCP Quân đội", "MBBank"),
        new("970407", "Techcombank", "Ngân hàng TMCP Kỹ thương Việt Nam", "Techcombank"),
        new("970416", "ACB", "Ngân hàng TMCP Á Châu", "ACB"),
        new("970432", "VPBank", "Ngân hàng TMCP Việt Nam Thịnh Vượng", "VPBank"),
        new("970423", "TPBank", "Ngân hàng TMCP Tiên Phong", "TPBank"),
        new("970403", "Sacombank", "Ngân hàng TMCP Sài Gòn Thương Tín", "Sacombank"),
        new("970437", "HDBank", "Ngân hàng TMCP Phát triển TP. Hồ Chí Minh", "HDBank"),
        new("970441", "VIB", "Ngân hàng TMCP Quốc tế Việt Nam", "VIB"),
        new("970431", "Eximbank", "Ngân hàng TMCP Xuất Nhập khẩu Việt Nam", "Eximbank"),
        new("970426", "MSB", "Ngân hàng TMCP Hàng Hải Việt Nam", "MSB"),
        new("970448", "OCB", "Ngân hàng TMCP Phương Đông", "OCB"),
        new("970440", "SeABank", "Ngân hàng TMCP Đông Nam Á", "SeABank"),
        new("970449", "LPBank", "Ngân hàng TMCP Lộc Phát Việt Nam", "LienVietPostBank"),
        new("970409", "BacABank", "Ngân hàng TMCP Bắc Á", "BacABank"),
    ];

    public static BankInfo EnsureBank(string? bin) =>
        Banks.FirstOrDefault(b => b.Bin == bin?.Trim()) ?? throw new BusinessRuleException("Hãy chọn ngân hàng trong danh sách.");

    public static string EnsureAccountNumber(string? number)
    {
        var value = (number ?? "").Replace(" ", "").Trim();
        if (value.Length is < 4 or > 30 || value.Any(c => !char.IsAsciiLetterOrDigit(c)))
            throw new BusinessRuleException("Số tài khoản gồm 4 đến 30 chữ số hoặc chữ cái, không có dấu cách hay ký tự đặc biệt.");
        return value.ToUpperInvariant();
    }

    /// <summary>"Công ty TNHH Tiệc cưới A" becomes "CONG TY TNHH TIEC CUOI A".</summary>
    public static string EnsureHolder(string? holder)
    {
        var decomposed = (holder ?? "").Trim().Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
        var plain = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) plain.Append(c);
        var value = string.Join(' ', plain.ToString().ToUpperInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (value.Length is < 2 or > 100 || value.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is ' ' or '.' or '-' or '&')))
            throw new BusinessRuleException("Tên chủ tài khoản cần 2 đến 100 ký tự (chữ, số, dấu cách, . - &).");
        return value;
    }

    /// <summary>Saving the same account again would only add noise to the log.</summary>
    public static void EnsureChanged(bool sameAsActive)
    {
        if (sameAsActive) throw new BusinessRuleException("Tài khoản này đang được dùng để nhận tiền, không có gì thay đổi. Muốn đối chiếu lại với SePay, hãy bấm \"Đối chiếu với SePay\".");
    }

    /// <summary>"MB Bank · ****6789": how an account appears in logs and emails.</summary>
    public static string Masked(string bankShortName, string accountNumber) =>
        $"{bankShortName} · ****{(accountNumber.Length > 4 ? accountNumber[^4..] : accountNumber)}";
}

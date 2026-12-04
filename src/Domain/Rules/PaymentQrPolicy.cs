using System.Globalization;

namespace Domain.Rules;

/// <summary>
/// The QR of a payment request is SePay's VietQR image (chosen by the business owner: SePay's QR, not one drawn by the system):
/// https://qr.sepay.vn/img?acc=…&amp;bank=…&amp;amount=…&amp;des=… with the bank name SePay expects (qr.sepay.vn/banks.json) and the transfer code as
/// content, so the bank app fills account, amount and content and SePay can match the transfer. Pure function.
/// </summary>
public static class PaymentQrPolicy
{
    public const string SepayQrBase = "https://qr.sepay.vn/img";

    /// <summary>The QR image URL, or null when the bank is not one SePay supports (then only the account and code are shown).</summary>
    public static string? SepayImageUrl(string? bankBin, string? accountNumber, decimal amount, string? code)
    {
        if (string.IsNullOrWhiteSpace(accountNumber) || string.IsNullOrWhiteSpace(code) || amount <= 0) return null;
        var bank = PaymentAccountPolicy.Banks.FirstOrDefault(b => b.Bin == bankBin);
        if (bank is null) return null;
        var whole = decimal.Truncate(amount).ToString(CultureInfo.InvariantCulture);
        return $"{SepayQrBase}?acc={Uri.EscapeDataString(accountNumber)}&bank={Uri.EscapeDataString(bank.SepayName)}&amount={whole}&des={Uri.EscapeDataString(code)}&template=compact";
    }
}

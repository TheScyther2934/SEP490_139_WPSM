using Domain.Rules;
using Xunit;

namespace Tests;

/// <summary>The QR of a payment request is the SePay VietQR image: bank name as SePay expects, whole amount, transfer code as content.</summary>
public class PaymentQrTests
{
    [Fact]
    public void Qr_url_uses_the_sepay_bank_name_the_whole_amount_and_the_code()
    {
        var url = PaymentQrPolicy.SepayImageUrl("970422", "0123453888", 38_700_000.00m, "MSKDC00000001U9JW");
        Assert.Equal("https://qr.sepay.vn/img?acc=0123453888&bank=MBBank&amount=38700000&des=MSKDC00000001U9JW&template=compact", url);
        Assert.Contains("bank=LienVietPostBank", PaymentQrPolicy.SepayImageUrl("970449", "1", 1m, "MSKDC00000001ABCD"));
    }

    [Theory]
    [InlineData("970428", "0123", 1, "MSKDC00000001ABCD")] // Nam A Bank: not supported by SePay, not in the list
    [InlineData("970422", "", 1, "MSKDC00000001ABCD")]
    [InlineData("970422", "0123", 0, "MSKDC00000001ABCD")]
    [InlineData("970422", "0123", 1, "")]
    public void No_qr_without_a_supported_bank_an_account_an_amount_and_a_code(string bin, string account, int amount, string code) =>
        Assert.Null(PaymentQrPolicy.SepayImageUrl(bin, account, amount, code));
}

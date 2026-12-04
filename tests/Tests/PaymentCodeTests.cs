using Domain.Rules;
using Domain.Services;
using Xunit;

namespace Tests;

/// <summary>Transfer content of payment requests: SePay structure (prefix + 14 letters/digits), deposit vs settlement, bank-mangled content.</summary>
public class PaymentCodeTests
{
    [Fact]
    public void Codes_follow_the_SePay_structure_and_tell_deposit_from_settlement()
    {
        var deposit = PaymentCodePolicy.Create("MSK", PaymentKinds.Deposit, 123, "K7PQ");
        var settlement = PaymentCodePolicy.Create("msk", PaymentKinds.Settlement, 99_999_999, "ZZ22");

        Assert.Equal("MSKDC00000123K7PQ", deposit);
        Assert.Equal("MSKTT99999999ZZ22", settlement);
        Assert.Equal(PaymentCodePolicy.SuffixLength, deposit.Length - "MSK".Length);
        Assert.True(PaymentCodePolicy.IsValid(deposit));
        Assert.Equal(PaymentKinds.Deposit, PaymentCodePolicy.KindOf(deposit.Substring(3, 2)));
        Assert.Equal(PaymentKinds.Settlement, PaymentCodePolicy.KindOf(settlement.Substring(3, 2)));
    }

    [Fact]
    public void Wrong_prefix_serial_check_or_kind_is_refused()
    {
        Assert.Throws<BusinessRuleException>(() => PaymentCodePolicy.EnsurePrefix("M"));
        Assert.Throws<BusinessRuleException>(() => PaymentCodePolicy.EnsurePrefix("MSK1"));
        Assert.Throws<BusinessRuleException>(() => PaymentCodePolicy.EnsurePrefix("ABCDEF"));
        Assert.Throws<BusinessRuleException>(() => PaymentCodePolicy.Create("MSK", PaymentKinds.Deposit, 0, "K7PQ"));
        Assert.Throws<BusinessRuleException>(() => PaymentCodePolicy.Create("MSK", PaymentKinds.Deposit, 100_000_000, "K7PQ"));
        Assert.Throws<BusinessRuleException>(() => PaymentCodePolicy.Create("MSK", PaymentKinds.Deposit, 1, "K0PQ"));
        Assert.Throws<BusinessRuleException>(() => PaymentCodePolicy.Create("MSK", PaymentKinds.Deposit, 1, "K7P"));
        Assert.Throws<BusinessRuleException>(() => PaymentCodePolicy.Create("MSK", "Refund", 1, "K7PQ"));
    }

    [Fact]
    public void Random_check_uses_only_unambiguous_characters()
    {
        var random = new Random(7);
        for (var i = 0; i < 500; i++)
        {
            var check = PaymentCodePolicy.NewCheck(random.Next);
            Assert.Equal(PaymentCodePolicy.CheckLength, check.Length);
            Assert.DoesNotContain(check, c => c is '0' or 'O' or '1' or 'I');
        }
    }

    [Theory]
    [InlineData("MSKDC00000123K7PQ")]
    [InlineData("MBVCB.3321.MSKDC00000123K7PQ.CT tu 0123 NGUYEN VAN A")]
    [InlineData("mskdc 00000123 k7pq chuyen tien coc")]
    [InlineData("NGUYEN VAN A chuyen khoan MSK-DC-00000123-K7PQ")]
    [InlineData("IBFT MSKDC00000123K7PQ MSKDC00000123K7PQ")]
    public void Code_is_found_in_bank_mangled_content(string content)
    {
        Assert.Equal(["MSKDC00000123K7PQ"], PaymentCodePolicy.FindAll(content, "MSK"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("chuyen tien coc dam cuoi")]
    [InlineData("MSKDC0000012K7PQ")]
    [InlineData("MSKXX00000123K7PQ")]
    [InlineData("ABCDC00000123K7PQ")]
    public void Content_without_a_code_matches_nothing(string? content)
    {
        Assert.Empty(PaymentCodePolicy.FindAll(content, "MSK"));
    }

    [Fact]
    public void Two_codes_in_one_transfer_are_both_reported_so_it_is_not_matched_automatically()
    {
        var codes = PaymentCodePolicy.FindAll("coc 2 tiec MSKDC00000123K7PQ va MSKDC00000124ABCD", "MSK");
        Assert.Equal(["MSKDC00000123K7PQ", "MSKDC00000124ABCD"], codes);
    }
}

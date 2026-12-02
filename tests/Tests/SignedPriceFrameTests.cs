using Domain.Rules;
using Xunit;

namespace Tests;

/// <summary>
/// I-030: the hall rent is signed at the hall's own price (Halls.BasePrice), outside the "Hall" service frame; a stage 2 adjustment
/// must not reject that line while its price is kept.
/// </summary>
public sealed class SignedPriceFrameTests
{
    [Fact]
    public void A_line_kept_at_its_signed_price_is_not_checked_against_the_frame() =>
        Assert.Null(Record.Exception(() => EventStagePolicy.EnsureWithinFrame("Thuê sảnh tiệc", 80_000_000m, 20_000_000m, 30_000_000m, signedPrice: 80_000_000m)));

    [Fact]
    public void A_changed_price_outside_the_frame_is_still_refused() =>
        Assert.Throws<BusinessRuleException>(() => EventStagePolicy.EnsureWithinFrame("Thuê sảnh tiệc", 85_000_000m, 20_000_000m, 30_000_000m, signedPrice: 80_000_000m));

    [Fact]
    public void A_new_line_outside_the_frame_is_refused() =>
        Assert.Throws<BusinessRuleException>(() => EventStagePolicy.EnsureWithinFrame("MC chương trình", 9_000_000m, 3_200_000m, 4_800_000m));

    [Fact]
    public void A_new_line_inside_the_frame_is_accepted() =>
        Assert.Null(Record.Exception(() => EventStagePolicy.EnsureWithinFrame("MC chương trình", 4_000_000m, 3_200_000m, 4_800_000m)));
}

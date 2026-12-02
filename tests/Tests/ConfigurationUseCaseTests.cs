using Application.Persistence;
using Application.UseCases.Configuration;
using Domain.Entities;
using Domain.Rules;
using Domain.Services;
using Infrastructure.Persistence;
using Infrastructure.Persistence.Repositories;
using Infrastructure.UseCases;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Tests;

/// <summary>Admin configuration (UC-37..UC-39): rules alone, then the use cases on an in-memory database.</summary>
public sealed class ConfigurationUseCaseTests
{
    private const int AdminId = 3;
    private readonly WpsmDbContext _db = TestFixtures.NewDb();
    private static DateOnly Today => VietnamTime.GetVietnamToday();

    [Fact]
    public void Categories_accept_vietnamese_or_english_names_and_unknown_ones_are_refused()
    {
        Assert.Equal("Catering", ServiceCategories.Normalize(" Ẩm thực "));
        Assert.Equal("Photo/Video", ServiceCategories.Normalize("media"));
        Assert.Equal("Quay chụp", ServiceCategories.Display("Photo/Video"));
        Assert.Throws<BusinessRuleException>(() => ServiceCategories.Normalize("Pháo hoa"));
    }

    [Fact]
    public void Price_frames_and_policies_take_effect_from_today_and_stay_coherent()
    {
        Assert.Throws<BusinessRuleException>(() => ConfigurationPolicy.ValidatePriceFrame(5, 4, null, Today));
        Assert.Throws<BusinessRuleException>(() => ConfigurationPolicy.ValidatePriceFrame(1, 4, Today.AddDays(-1), Today));
        Assert.Equal(Today, ConfigurationPolicy.ValidatePriceFrame(1, 4, null, Today));

        Assert.Equal(Today, ConfigurationPolicy.ValidateEventPolicy(EventPolicy.Default, null, Today));
        Assert.Throws<BusinessRuleException>(() => ConfigurationPolicy.ValidateEventPolicy(EventPolicy.Default with { MaxDecreaseRatio = 80 }, null, Today));
        Assert.Throws<BusinessRuleException>(() => ConfigurationPolicy.ValidateEventPolicy(EventPolicy.Default with { LockDays = 5 }, null, Today));
        Assert.Throws<BusinessRuleException>(() => ConfigurationPolicy.ValidateEventPolicy(EventPolicy.Default with { LockDays = 20 }, null, Today));
        Assert.Null(ConfigurationPolicy.ValidateHotline("  "));
        Assert.Throws<BusinessRuleException>(() => ConfigurationPolicy.ValidateHotline("0976-ABC"));
    }

    private ConfigurationStore Store() => new(_db);

    private async Task SeedAsync()
    {
        _db.Users.Add(TestFixtures.NewUser(AdminId, "Admin", "admin@test.local", "Admin"));
        _db.ServiceCatalogItems.Add(TestFixtures.NewCatalogItem(11, "Thực đơn tiệc 8 món", "Catering", "Bàn", 3_500_000m));
        _db.PriceFrames.Add(new PriceFrame { PriceFrameId = 7, ItemId = 11, MinPrice = 3_000_000m, MaxPrice = 4_000_000m, EffectiveFrom = Today.AddDays(-30), UpdatedBy = AdminId, UpdatedAt = DateTime.UtcNow });
        await _db.SaveChangesAsync();
    }

    [Fact]
    public async Task Catalog_names_are_unique_within_a_category()
    {
        await SeedAsync();

        var added = await new AddCatalogItem(Store(), new UnitOfWork(_db)).HandleAsync(new CatalogItemCommand(" Thực đơn chay ", "ẩm thực", " Bàn ", 2_800_000m, true), AdminId);
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            new AddCatalogItem(Store(), new UnitOfWork(_db)).HandleAsync(new CatalogItemCommand("Thực đơn chay", "Catering", "Bàn", 1m, true), AdminId));
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            new UpdateCatalogItem(Store(), new UnitOfWork(_db)).HandleAsync(11, new CatalogItemCommand("Thực đơn chay", "Catering", "Bàn", 1m, true), AdminId));
        var off = await new SetCatalogItemStatus(Store(), new UnitOfWork(_db)).HandleAsync(11, false);

        Assert.Equal(("Thực đơn chay", "Ẩm thực", "Bàn"), (added.Name, added.Category, added.Unit));
        Assert.False(off!.Active);
        Assert.Null(await new SetCatalogItemStatus(Store(), new UnitOfWork(_db)).HandleAsync(999, true));
    }

    [Fact]
    public async Task A_price_frame_from_a_new_date_adds_a_version_and_the_same_date_changes_it()
    {
        await SeedAsync();
        var update = new UpdatePriceFrame(Store(), new UnitOfWork(_db));

        await update.HandleAsync(7, new PriceFrameCommand(3_200_000m, 4_200_000m, Today.AddDays(5)), AdminId);
        await update.HandleAsync(7, new PriceFrameCommand(3_300_000m, 4_300_000m, Today.AddDays(5)), AdminId);

        var frames = await _db.PriceFrames.AsNoTracking().OrderBy(f => f.EffectiveFrom).ToListAsync();
        Assert.Equal(2, frames.Count);
        Assert.Equal((3_000_000m, 3_300_000m), (frames[0].MinPrice, frames[1].MinPrice));
    }

    [Fact]
    public void The_default_price_widens_the_frame_and_a_frame_must_contain_it()
    {
        Assert.Equal((800_000m, 1_200_000m), ConfigurationPolicy.InitialFrame(1_000_000m));
        Assert.Equal((800m, 1_200m), ConfigurationPolicy.WidenToInclude(800m, 1_200m, 1_000m));   // inside: unchanged
        Assert.Equal((700m, 1_200m), ConfigurationPolicy.WidenToInclude(800m, 1_200m, 700m));     // below: new floor
        Assert.Equal((800m, 1_500m), ConfigurationPolicy.WidenToInclude(800m, 1_200m, 1_500m));   // above: new ceiling
        ConfigurationPolicy.EnsureFrameContainsDefaultPrice(800m, 1_200m, 800m);
        ConfigurationPolicy.EnsureFrameContainsDefaultPrice(800m, 1_200m, 1_200m);
        Assert.Throws<BusinessRuleException>(() => ConfigurationPolicy.EnsureFrameContainsDefaultPrice(900m, 1_200m, 800m));
        Assert.Throws<BusinessRuleException>(() => ConfigurationPolicy.EnsureFrameContainsDefaultPrice(500m, 700m, 800m));
    }

    [Fact]
    public async Task A_new_service_gets_a_frame_of_twenty_percent_from_today()
    {
        await SeedAsync();

        var added = await new AddCatalogItem(Store(), new UnitOfWork(_db)).HandleAsync(new CatalogItemCommand("Pháo hoa lạnh", "Decor", "Bộ", 1_000_000m, true), AdminId);

        var frame = await _db.PriceFrames.AsNoTracking().SingleAsync(f => f.ItemId == int.Parse(added.Id));
        Assert.Equal((800_000m, 1_200_000m, Today, AdminId), (frame.MinPrice, frame.MaxPrice, frame.EffectiveFrom, frame.UpdatedBy));
        Assert.Equal((800_000m, 1_200_000m), (added.MinPrice, added.MaxPrice));
        Assert.Contains(await new ConfigurationRepository(_db).GetPriceFramesAsync(), f => f.CatalogItemId == int.Parse(added.Id));
    }

    [Fact]
    public async Task A_price_above_the_ceiling_raises_it_from_today_and_keeps_the_old_version()
    {
        await SeedAsync();   // frame 3.0–4.0 M from 30 days ago
        var update = new UpdateCatalogItem(Store(), new UnitOfWork(_db));

        var view = await update.HandleAsync(11, new CatalogItemCommand("Thực đơn tiệc 8 món", "Catering", "Bàn", 4_500_000m, true), AdminId);

        var frames = await _db.PriceFrames.AsNoTracking().Where(f => f.ItemId == 11).OrderBy(f => f.EffectiveFrom).ToListAsync();
        Assert.Equal(2, frames.Count);
        Assert.Equal((3_000_000m, 4_000_000m), (frames[0].MinPrice, frames[0].MaxPrice));       // history unchanged
        Assert.Equal((3_000_000m, 4_500_000m, Today), (frames[1].MinPrice, frames[1].MaxPrice, frames[1].EffectiveFrom));
        Assert.Equal((3_000_000m, 4_500_000m), (view!.MinPrice, view.MaxPrice));
    }

    [Fact]
    public async Task A_price_below_the_floor_lowers_it_in_today_and_later_frames_and_a_price_inside_changes_nothing()
    {
        await SeedAsync();
        _db.PriceFrames.Add(new PriceFrame { PriceFrameId = 8, ItemId = 11, MinPrice = 3_200_000m, MaxPrice = 4_200_000m, EffectiveFrom = Today.AddDays(10), UpdatedBy = AdminId, UpdatedAt = DateTime.UtcNow });
        await _db.SaveChangesAsync();

        await new UpdateCatalogItem(Store(), new UnitOfWork(_db)).HandleAsync(11, new CatalogItemCommand("Thực đơn tiệc 8 món", "Catering", "Bàn", 3_500_000m, true), AdminId);
        Assert.Equal(2, await _db.PriceFrames.CountAsync());   // inside both frames: no new version

        await new UpdateCatalogItem(Store(), new UnitOfWork(_db)).HandleAsync(11, new CatalogItemCommand("Thực đơn tiệc 8 món", "Catering", "Bàn", 2_500_000m, true), AdminId);
        var frames = await _db.PriceFrames.AsNoTracking().OrderBy(f => f.EffectiveFrom).ToListAsync();
        Assert.Equal(new[] { 3_000_000m, 2_500_000m, 2_500_000m }, frames.Select(f => f.MinPrice));
        Assert.Equal(new[] { 4_000_000m, 4_000_000m, 4_200_000m }, frames.Select(f => f.MaxPrice));
    }

    [Fact]
    public async Task A_service_without_a_frame_gets_one_when_edited()
    {
        await SeedAsync();
        _db.ServiceCatalogItems.Add(TestFixtures.NewCatalogItem(12, "MC song ngữ", "MC", "Buổi", 5_000_000m));
        await _db.SaveChangesAsync();

        var view = await new UpdateCatalogItem(Store(), new UnitOfWork(_db)).HandleAsync(12, new CatalogItemCommand("MC song ngữ", "MC", "Buổi", 5_000_000m, true), AdminId);

        Assert.Equal((4_000_000m, 6_000_000m), (view!.MinPrice, view.MaxPrice));
        Assert.Single(await _db.PriceFrames.Where(f => f.ItemId == 12).ToListAsync());
    }

    [Fact]
    public async Task The_price_frame_screen_refuses_a_frame_without_the_default_price()
    {
        await SeedAsync();   // default price 3.5 M
        var update = new UpdatePriceFrame(Store(), new UnitOfWork(_db));

        await Assert.ThrowsAsync<BusinessRuleException>(() => update.HandleAsync(7, new PriceFrameCommand(3_600_000m, 4_000_000m), AdminId));
        await Assert.ThrowsAsync<BusinessRuleException>(() => update.HandleAsync(7, new PriceFrameCommand(2_000_000m, 3_400_000m, Today.AddDays(3)), AdminId));
        Assert.NotNull(await update.HandleAsync(7, new PriceFrameCommand(3_500_000m, 3_500_000m), AdminId));
        Assert.Equal(1, await _db.PriceFrames.CountAsync(f => f.MinPrice == 3_500_000m));
    }

    [Fact]
    public async Task Policies_add_versions_only_for_changed_values_and_save_the_hotline()
    {
        await SeedAsync();
        var update = new UpdateEventPolicies(Store(), new ConfigurationRepository(_db), new UnitOfWork(_db));
        var d = EventPolicy.Default;

        var view = await update.HandleAsync(new PolicyCommand(40, d.MaxDecreaseRatio, d.BookingMinDays, d.BookingMaxDays, d.LockDays, d.SupplierDeadlineDays,
            d.SettlementDueDays, " 0901 234 567 "), AdminId);

        Assert.Equal((40m, "0901 234 567"), (view.DepositRatio, view.Hotline));
        Assert.Equal(EventPolicy.Keys.DepositRatio, (await _db.PolicyConfigs.SingleAsync()).PolicyType);
        await Assert.ThrowsAsync<BusinessRuleException>(() => update.HandleAsync(new PolicyCommand(80, 30, 15, 90, 10, 8, 7), AdminId));
    }
}

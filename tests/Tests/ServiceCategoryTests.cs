using Application.Persistence;
using Application.UseCases.Configuration;
using Domain.Entities;
using Domain.Rules;
using Domain.Services;
using Infrastructure.Persistence;
using Infrastructure.UseCases;
using Xunit;

namespace Tests;

// The category list in force is shared by the whole process (ServiceCategories.Use): these tests run alone and put the default list back.
[CollectionDefinition(nameof(ServiceCategoryCollection), DisableParallelization = true)]
public sealed class ServiceCategoryCollection;

/// <summary>Service categories (A-22): add, rename, turn off; Hall is fixed; the list in force follows the table.</summary>
[Collection(nameof(ServiceCategoryCollection))]
public sealed class ServiceCategoryTests : IDisposable
{
    private readonly WpsmDbContext _db = TestFixtures.NewDb();

    public ServiceCategoryTests()
    {
        foreach (var e in ServiceCategories.Defaults)
            _db.ServiceCategories.Add(new ServiceCategory { Code = e.Code, DisplayName = e.DisplayName, SortOrder = e.SortOrder, IsActive = true, IsSystem = e.Code == "Hall" });
        _db.ServiceCatalogItems.AddRange(TestFixtures.NewCatalogItem(11, "Thực đơn", "Catering", "Bàn", 3_500_000m),
            TestFixtures.NewCatalogItem(12, "Áo dài cũ", "Attire", "Bộ", 2_000_000m, "Inactive"));
        _db.SaveChanges();
    }

    public void Dispose()
    {
        ServiceCategories.Use(ServiceCategories.Defaults);
        _db.Dispose();
    }

    private ServiceCategoryStore Store() => new(_db);

    [Fact]
    public void Codes_and_names_are_checked()
    {
        Assert.Equal(("Flowers", "Hoa cưới"), CategoryPolicy.Validate(" Flowers ", " Hoa cưới "));
        Assert.Equal("Photo/Video", CategoryPolicy.Validate("Photo/Video", "Quay chụp").Code);
        Assert.Throws<BusinessRuleException>(() => CategoryPolicy.Validate("Hoa cưới", "Hoa cưới"));   // the code is English, no accents
        Assert.Throws<BusinessRuleException>(() => CategoryPolicy.Validate("9Flowers", "Hoa"));
        Assert.Throws<BusinessRuleException>(() => CategoryPolicy.Validate("Flowers", ""));
        Assert.Equal("Catering", ServiceCategories.Normalize(" Ẩm thực "));
        Assert.Equal("Photo/Video", ServiceCategories.Normalize("media"));   // older name
        Assert.Throws<BusinessRuleException>(() => ServiceCategories.Normalize("Pháo hoa"));
    }

    [Fact]
    public async Task A_new_category_is_offered_at_once_and_codes_and_names_are_unique()
    {
        var added = await new AddServiceCategory(Store(), new UnitOfWork(_db)).HandleAsync(new ServiceCategoryCommand("Flowers", "Hoa cưới", 13, true));

        Assert.Equal(("Flowers", "Hoa cưới", true, false), (added.Code, added.Name, added.Active, added.IsSystem));
        Assert.Equal("Flowers", ServiceCategories.NormalizeActive("hoa cưới"));   // in force without a restart
        Assert.Equal("Hoa cưới", ServiceCategories.Display("Flowers"));
        await Assert.ThrowsAsync<BusinessRuleException>(() => new AddServiceCategory(Store(), new UnitOfWork(_db)).HandleAsync(new ServiceCategoryCommand("flowers", "Hoa", 13, true)));
        await Assert.ThrowsAsync<BusinessRuleException>(() => new AddServiceCategory(Store(), new UnitOfWork(_db)).HandleAsync(new ServiceCategoryCommand("Blooms", "Hoa cưới", 13, true)));
    }

    [Fact]
    public async Task Rename_and_turn_off_follow_the_rules()
    {
        var update = new UpdateServiceCategory(Store(), new UnitOfWork(_db));

        var renamed = await update.HandleAsync("Attire", new ServiceCategoryCommand(null, "Trang phục cưới", 7, false));   // no active service: may turn off
        Assert.Equal(("Trang phục cưới", false), (renamed!.Name, renamed.Active));
        var off = Assert.Throws<BusinessRuleException>(() => ServiceCategories.NormalizeActive("Trang phục cưới"));
        Assert.Contains("ngừng dùng", off.Message);
        Assert.Equal("Attire", ServiceCategories.Normalize("Trang phục cưới"));   // old data still reads

        var busy = await Assert.ThrowsAsync<BusinessRuleException>(() => update.HandleAsync("Catering", new ServiceCategoryCommand(null, "Ẩm thực", 2, false)));
        Assert.Contains("1 dịch vụ", busy.Message);
        await Assert.ThrowsAsync<BusinessRuleException>(() => update.HandleAsync("Hall", new ServiceCategoryCommand(null, "Phòng tiệc", 1, true)));
        await Assert.ThrowsAsync<BusinessRuleException>(() => update.HandleAsync("Hall", new ServiceCategoryCommand(null, "Sảnh", 1, false)));
        Assert.NotNull(await update.HandleAsync("Hall", new ServiceCategoryCommand(null, "Sảnh", 0, true)));   // only the order changes
        Assert.Null(await update.HandleAsync("Nope", new ServiceCategoryCommand(null, "X", 1, true)));
    }

    [Fact]
    public async Task The_admin_list_counts_services_and_pickers_get_active_categories()
    {
        await new UpdateServiceCategory(Store(), new UnitOfWork(_db)).HandleAsync("Attire", new ServiceCategoryCommand(null, "Trang phục", 7, false));

        var all = await new ListServiceCategories(Store()).HandleAsync(false);
        var active = await new ListServiceCategories(Store()).HandleAsync(true);

        Assert.Equal(12, all.Count);
        Assert.Equal(11, active.Count);
        Assert.Equal((1, 1), (all.Single(c => c.Code == "Catering").Services, all.Single(c => c.Code == "Catering").ActiveServices));
        Assert.Equal("Hall", all[0].Code);
        Assert.True(all[0].IsSystem);
    }
}

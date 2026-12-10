using Application.Persistence;
using Domain.Entities;
using Domain.Rules;
using Domain.Services;

namespace Application.UseCases.Configuration;

/// <summary>Data access for the Admin configuration use cases; implemented in Infrastructure. Entities come back tracked.</summary>
public interface IConfigurationStore
{
    Task<bool> CatalogNameTakenAsync(string category, string name, int? exceptItemId, CancellationToken cancellationToken = default);
    Task<ServiceCatalogItem?> GetCatalogItemAsync(int itemId, CancellationToken cancellationToken = default);
    void Add(ServiceCatalogItem item);
    Task<Supplier?> GetSupplierAsync(int supplierId, CancellationToken cancellationToken = default);
    /// <summary>The price frame with its service.</summary>
    Task<PriceFrame?> GetPriceFrameAsync(int priceFrameId, CancellationToken cancellationToken = default);
    Task<PriceFrame?> GetPriceFrameAsync(int itemId, DateOnly effectiveFrom, CancellationToken cancellationToken = default);
    /// <summary>The frame of the service in force on the day, then the frames scheduled after it, by date.</summary>
    Task<IReadOnlyList<PriceFrame>> GetFramesFromAsync(int itemId, DateOnly day, CancellationToken cancellationToken = default);
    void Add(PriceFrame frame);
    /// <summary>The policy in force today (latest value of each key; defaults for missing keys).</summary>
    Task<EventPolicy> GetPolicyInForceAsync(CancellationToken cancellationToken = default);
    Task<PolicyConfig?> GetPolicyRowAsync(string policyType, DateOnly effectiveFrom, CancellationToken cancellationToken = default);
    void Add(PolicyConfig row);
    Task<SystemSetting?> GetSettingAsync(string key, CancellationToken cancellationToken = default);
    void Add(SystemSetting setting);
}

internal static class CatalogViews
{
    public static CatalogItemView View(ServiceCatalogItem x, PriceFrame? inForce) =>
        new(x.ItemId.ToString(), x.Name, ServiceCategories.Display(x.Category), x.Unit, x.DefaultPrice, x.Status == ServiceCatalogItem.Active, x.RequiresSupplier,
            inForce?.MinPrice, inForce?.MaxPrice, x.SupplierId, x.Supplier?.Name);
}

/// <summary>Use case (UC-37, A-03): the Admin adds a service; its first price frame (±20% of the default price) starts today, saved together.</summary>
public sealed class AddCatalogItem(IConfigurationStore store, IUnitOfWork unitOfWork)
{
    public async Task<CatalogItemView> HandleAsync(CatalogItemCommand command, int adminId, CancellationToken cancellationToken = default)
    {
        var category = ServiceCategories.NormalizeActive(command.Category);
        var (name, unit) = ConfigurationPolicy.ValidateCatalogItem(command.Name, command.Unit, command.BasePrice);
        ConfigurationPolicy.EnsureNameFree(await store.CatalogNameTakenAsync(category, name, null, cancellationToken));
        var supplier = command.SupplierId is { } supplierId
            ? await store.GetSupplierAsync(supplierId, cancellationToken) ?? throw new BusinessRuleException("Không tìm thấy nhà cung cấp.")
            : null;
        var item = ServiceCatalogItem.Create(name, category, unit, command.BasePrice, command.Active, command.RequiresSupplier ?? false, supplier?.SupplierId);
        item.Supplier = supplier;
        var (min, max) = ConfigurationPolicy.InitialFrame(command.BasePrice);
        var frame = PriceFrame.Create(0, VietnamTime.GetVietnamToday(), min, max, adminId, DateTime.UtcNow);
        item.PriceFrames.Add(frame);   // the key of the frame is set from the new service in the same save
        store.Add(item);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return CatalogViews.View(item, frame);
    }
}

/// <summary>
/// Use case (UC-37): the Admin edits a catalog service; signed service lines are not touched. The default price always stays inside the
/// price frame: a price below the floor becomes the new floor, above the ceiling the new ceiling, in the frame in force today (as a new
/// version from today) and in every frame scheduled later. A service without a frame gets one (±20%).
/// </summary>
public sealed class UpdateCatalogItem(IConfigurationStore store, IUnitOfWork unitOfWork)
{
    public async Task<CatalogItemView?> HandleAsync(int itemId, CatalogItemCommand command, int adminId, CancellationToken cancellationToken = default)
    {
        var item = await store.GetCatalogItemAsync(itemId, cancellationToken);
        if (item is null) return null;
        var category = ServiceCategories.NormalizeActive(command.Category);
        var (name, unit) = ConfigurationPolicy.ValidateCatalogItem(command.Name, command.Unit, command.BasePrice);
        ConfigurationPolicy.EnsureNameFree(await store.CatalogNameTakenAsync(category, name, itemId, cancellationToken));
        var supplier = command.SupplierId is { } supplierId
            ? await store.GetSupplierAsync(supplierId, cancellationToken) ?? throw new BusinessRuleException("Không tìm thấy nhà cung cấp.")
            : null;
        item.Edit(name, category, unit, command.BasePrice, command.Active, command.RequiresSupplier, supplier?.SupplierId);
        item.Supplier = supplier;
        var inForce = await KeepPriceInFramesAsync(itemId, command.BasePrice, adminId, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return CatalogViews.View(item, inForce);
    }

    /// <summary>Widens the frames from today to contain the price; returns the frame in force today after the change.</summary>
    private async Task<PriceFrame> KeepPriceInFramesAsync(int itemId, decimal price, int adminId, CancellationToken cancellationToken)
    {
        var today = VietnamTime.GetVietnamToday();
        var now = DateTime.UtcNow;
        var frames = await store.GetFramesFromAsync(itemId, today, cancellationToken);
        if (frames.Count == 0 || frames[0].EffectiveFrom > today)
        {
            var (min, max) = ConfigurationPolicy.InitialFrame(price);
            var created = PriceFrame.Create(itemId, today, min, max, adminId, now);
            store.Add(created);
            foreach (var later in frames) Widen(later);
            return created;
        }

        PriceFrame? inForce = null;
        foreach (var frame in frames)
        {
            var (min, max) = ConfigurationPolicy.WidenToInclude(frame.MinPrice, frame.MaxPrice, price);
            var changed = min != frame.MinPrice || max != frame.MaxPrice;
            if (frame.EffectiveFrom < today)
            {
                // The frame in force started earlier: it is history for contracts signed under it, so the change is a new version from today.
                inForce = changed ? PriceFrame.Create(itemId, today, min, max, adminId, now) : frame;
                if (changed) store.Add(inForce);
            }
            else
            {
                if (changed) frame.Change(min, max, adminId, now);
                inForce ??= frame;
            }
        }
        return inForce!;

        void Widen(PriceFrame frame)
        {
            var (min, max) = ConfigurationPolicy.WidenToInclude(frame.MinPrice, frame.MaxPrice, price);
            if (min != frame.MinPrice || max != frame.MaxPrice) frame.Change(min, max, adminId, now);
        }
    }
}

/// <summary>Use case (UC-37): the Admin turns a catalog service on or off (off: no longer offered for new events).</summary>
public sealed class SetCatalogItemStatus(IConfigurationStore store, IUnitOfWork unitOfWork)
{
    public async Task<CatalogItemView?> HandleAsync(int itemId, bool active, CancellationToken cancellationToken = default)
    {
        var item = await store.GetCatalogItemAsync(itemId, cancellationToken);
        if (item is null) return null;
        item.SetActive(active);
        var today = VietnamTime.GetVietnamToday();
        var frames = await store.GetFramesFromAsync(itemId, today, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return CatalogViews.View(item, frames.FirstOrDefault(f => f.EffectiveFrom <= today));
    }
}

/// <summary>
/// Use case (UC-38, A-05): the Admin sets the price frame of a service from a date. A new date adds a version; the same date changes
/// that version. Earlier versions stay for the contracts signed under them.
/// </summary>
public sealed class UpdatePriceFrame(IConfigurationStore store, IUnitOfWork unitOfWork)
{
    public async Task<PriceFrameView?> HandleAsync(int priceFrameId, PriceFrameCommand command, int adminId, CancellationToken cancellationToken = default)
    {
        var effective = ConfigurationPolicy.ValidatePriceFrame(command.MinPrice, command.MaxPrice, command.EffectiveFrom, VietnamTime.GetVietnamToday());
        var current = await store.GetPriceFrameAsync(priceFrameId, cancellationToken);
        if (current is null) return null;
        ConfigurationPolicy.EnsureFrameContainsDefaultPrice(command.MinPrice, command.MaxPrice, current.Item.DefaultPrice);
        var now = DateTime.UtcNow;
        var target = await store.GetPriceFrameAsync(current.ItemId, effective, cancellationToken);
        if (target is null)
        {
            target = PriceFrame.Create(current.ItemId, effective, command.MinPrice, command.MaxPrice, adminId, now);
            store.Add(target);
        }
        else target.Change(command.MinPrice, command.MaxPrice, adminId, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new PriceFrameView(target.PriceFrameId.ToString(), current.Item.Name, ServiceCategories.Display(current.Item.Category),
            target.MinPrice, target.MaxPrice, "VND", current.ItemId, current.Item.DefaultPrice);
    }
}

/// <summary>
/// Use case (UC-39, A-06): the Admin saves a new version of the event policy from a date, and the hotline. Values unchanged today add
/// no version. Events keep the stages they were planned with until the new version takes effect.
/// </summary>
public sealed class UpdateEventPolicies(IConfigurationStore store, IConfigurationRepository reads, IUnitOfWork unitOfWork)
{
    public async Task<PolicyView> HandleAsync(PolicyCommand command, int adminId, CancellationToken cancellationToken = default)
    {
        var today = VietnamTime.GetVietnamToday();
        var inForce = await store.GetPolicyInForceAsync(cancellationToken);
        // Older clients do not send the deposit transfer days: the value in force is kept.
        var wanted = new EventPolicy(command.DepositRatio, command.MaxDecreaseRatio, command.BookingMinDays, command.BookingMaxDays,
            command.LockDays, command.SupplierDeadlineDays, command.SettlementDueDays, command.DepositTransferDays ?? inForce.DepositTransferDays);
        var effective = ConfigurationPolicy.ValidateEventPolicy(wanted, command.EffectiveFrom, today);
        var hotline = ConfigurationPolicy.ValidateHotline(command.Hotline);

        var current = ConfigurationPolicy.Values(inForce);
        var now = DateTime.UtcNow;
        foreach (var (type, value) in ConfigurationPolicy.Values(wanted))
        {
            if (current[type] == value && effective == today) continue;   // unchanged: no new version
            var row = await store.GetPolicyRowAsync(type, effective, cancellationToken);
            if (row is null) store.Add(PolicyConfig.Create(type, value, effective, adminId, now));
            else row.Change(value, adminId, now);
        }

        if (hotline is not null)
        {
            var setting = await store.GetSettingAsync(SystemSetting.HotlineKey, cancellationToken);
            if (setting is null) store.Add(SystemSetting.Create(SystemSetting.HotlineKey, hotline, adminId, now));
            else setting.Change(hotline, adminId, now);
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await reads.GetPoliciesAsync(cancellationToken);
    }
}

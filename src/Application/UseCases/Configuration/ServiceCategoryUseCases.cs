using Application.Persistence;
using Domain.Entities;
using Domain.Rules;
using Domain.Services;

namespace Application.UseCases.Configuration;

/// <summary>Data access for the service categories (A-22); implemented in Infrastructure.</summary>
public interface IServiceCategoryStore
{
    Task<ServiceCategory?> GetAsync(string code, CancellationToken cancellationToken = default);
    Task<bool> CodeTakenAsync(string code, CancellationToken cancellationToken = default);
    Task<bool> NameTakenAsync(string name, string? exceptCode, CancellationToken cancellationToken = default);
    Task<int> ActiveServicesAsync(string code, CancellationToken cancellationToken = default);
    void Add(ServiceCategory category);
    /// <summary>Every category with its service counts (Admin), or the active ones (every role), by sort order.</summary>
    Task<IReadOnlyList<ServiceCategoryView>> GetViewsAsync(bool activeOnly, CancellationToken cancellationToken = default);
    /// <summary>Puts the saved list in force for the rules and the read models (ServiceCategories.Use).</summary>
    Task ReloadAsync(CancellationToken cancellationToken = default);
}

/// <summary>Use case (A-22): the service categories. Pickers get the active ones; the Admin gets all with their counts.</summary>
public sealed class ListServiceCategories(IServiceCategoryStore store)
{
    public Task<IReadOnlyList<ServiceCategoryView>> HandleAsync(bool activeOnly, CancellationToken cancellationToken = default) =>
        store.GetViewsAsync(activeOnly, cancellationToken);
}

/// <summary>Use case (A-22): the Admin adds a category (English code, Vietnamese name). It can be used for services at once.</summary>
public sealed class AddServiceCategory(IServiceCategoryStore store, IUnitOfWork unitOfWork)
{
    public async Task<ServiceCategoryView> HandleAsync(ServiceCategoryCommand command, CancellationToken cancellationToken = default)
    {
        var (code, name) = CategoryPolicy.Validate(command.Code, command.Name);
        CategoryPolicy.EnsureFree(await store.CodeTakenAsync(code, cancellationToken), await store.NameTakenAsync(name, null, cancellationToken));
        if (command.SortOrder is < 0 or > 999) throw new BusinessRuleException("Thứ tự hiển thị phải từ 0 đến 999.");
        var category = ServiceCategory.Create(code, name, command.SortOrder);
        store.Add(category);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await store.ReloadAsync(cancellationToken);
        return (await store.GetViewsAsync(false, cancellationToken)).Single(c => c.Code == code);
    }
}

/// <summary>
/// Use case (A-22): the Admin renames, reorders or turns a category on/off. The code never changes (services store it). Hall is fixed;
/// a category with active services cannot be turned off. Null when not found.
/// </summary>
public sealed class UpdateServiceCategory(IServiceCategoryStore store, IUnitOfWork unitOfWork)
{
    public async Task<ServiceCategoryView?> HandleAsync(string code, ServiceCategoryCommand command, CancellationToken cancellationToken = default)
    {
        var category = await store.GetAsync(code, cancellationToken);
        if (category is null) return null;
        var name = CategoryPolicy.ValidateName(command.Name);
        if (command.SortOrder is < 0 or > 999) throw new BusinessRuleException("Thứ tự hiển thị phải từ 0 đến 999.");
        CategoryPolicy.EnsureFree(false, await store.NameTakenAsync(name, category.Code, cancellationToken));
        var turnedOff = category.IsActive && !command.Active;
        CategoryPolicy.EnsureCanChange(category.IsSystem, name != category.DisplayName, turnedOff,
            turnedOff ? await store.ActiveServicesAsync(category.Code, cancellationToken) : 0);
        category.Change(name, command.SortOrder, command.Active);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await store.ReloadAsync(cancellationToken);
        return (await store.GetViewsAsync(false, cancellationToken)).Single(c => c.Code == category.Code);
    }
}

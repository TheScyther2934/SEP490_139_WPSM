using Domain.Entities;
using Domain.Rules;

namespace Application.UseCases.Configuration;

public sealed record CoordinationTaskRuleView(
    int RuleId, string Category, string CategoryName, int SortOrder, string TaskName, bool PerItem, string Department,
    int? DayOffset, string? AtTime, int? MinutesBeforeSlot, bool ProofRequired);

public sealed record CoordinationTaskRuleCommand(
    string? Category, int SortOrder, string? TaskName, bool PerItem, string? Department,
    int? DayOffset, string? AtTime, int? MinutesBeforeSlot, bool ProofRequired);

/// <summary>Data access for CoordinationTaskRules (Admin-configured task-generation rules); implemented in Infrastructure.</summary>
public interface ICoordinationTaskRuleStore
{
    Task<IReadOnlyList<CoordinationTaskRuleView>> GetViewsAsync(CancellationToken cancellationToken = default);
    Task<CoordinationTaskRule?> GetAsync(int ruleId, CancellationToken cancellationToken = default);
    Task<bool> CategoryExistsAsync(string category, CancellationToken cancellationToken = default);
    void Add(CoordinationTaskRule rule);
    void Remove(CoordinationTaskRule rule);
}

internal static class CoordinationTaskRuleTime
{
    public static TimeOnly? Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (!TimeOnly.TryParseExact(value.Trim(), "HH:mm", out var time)) throw new BusinessRuleException("Giờ không hợp lệ, cần dạng HH:mm.");
        return time;
    }
}

/// <summary>Use case: Admin reads every task-generation rule, grouped and ordered by category on the client.</summary>
public sealed class ListCoordinationTaskRules(ICoordinationTaskRuleStore store)
{
    public Task<IReadOnlyList<CoordinationTaskRuleView>> HandleAsync(CancellationToken cancellationToken = default) =>
        store.GetViewsAsync(cancellationToken);
}

/// <summary>Use case: Admin adds a rule for a service category (a category can have several, ordered steps).</summary>
public sealed class AddCoordinationTaskRule(ICoordinationTaskRuleStore store, IUnitOfWork unitOfWork)
{
    public async Task<IReadOnlyList<CoordinationTaskRuleView>> HandleAsync(CoordinationTaskRuleCommand command, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.Category) || !await store.CategoryExistsAsync(command.Category, cancellationToken))
            throw new BusinessRuleException("Danh mục dịch vụ không tồn tại.");
        var details = CoordinationTaskRulePolicy.Validate(command.Category, command.SortOrder, command.TaskName, command.PerItem, command.Department,
            command.DayOffset, CoordinationTaskRuleTime.Parse(command.AtTime), command.MinutesBeforeSlot, command.ProofRequired);
        store.Add(new CoordinationTaskRule
        {
            Category = details.Category, SortOrder = details.SortOrder, TaskName = details.TaskName, PerItem = details.PerItem,
            Department = details.Department, DayOffset = details.DayOffset, AtTime = details.AtTime, MinutesBeforeSlot = details.MinutesBeforeSlot,
            ProofRequired = details.ProofRequired
        });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await store.GetViewsAsync(cancellationToken);
    }
}

/// <summary>Use case: Admin edits a rule. Null when not found.</summary>
public sealed class UpdateCoordinationTaskRule(ICoordinationTaskRuleStore store, IUnitOfWork unitOfWork)
{
    public async Task<IReadOnlyList<CoordinationTaskRuleView>?> HandleAsync(int ruleId, CoordinationTaskRuleCommand command, CancellationToken cancellationToken = default)
    {
        var rule = await store.GetAsync(ruleId, cancellationToken);
        if (rule is null) return null;
        if (string.IsNullOrWhiteSpace(command.Category) || !await store.CategoryExistsAsync(command.Category, cancellationToken))
            throw new BusinessRuleException("Danh mục dịch vụ không tồn tại.");
        var details = CoordinationTaskRulePolicy.Validate(command.Category, command.SortOrder, command.TaskName, command.PerItem, command.Department,
            command.DayOffset, CoordinationTaskRuleTime.Parse(command.AtTime), command.MinutesBeforeSlot, command.ProofRequired);
        rule.Category = details.Category;
        rule.SortOrder = details.SortOrder;
        rule.TaskName = details.TaskName;
        rule.PerItem = details.PerItem;
        rule.Department = details.Department;
        rule.DayOffset = details.DayOffset;
        rule.AtTime = details.AtTime;
        rule.MinutesBeforeSlot = details.MinutesBeforeSlot;
        rule.ProofRequired = details.ProofRequired;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await store.GetViewsAsync(cancellationToken);
    }
}

/// <summary>Use case: Admin removes a rule (a category with no rule left simply stops auto-generating, Manager still adds tasks by hand). False when not found.</summary>
public sealed class DeleteCoordinationTaskRule(ICoordinationTaskRuleStore store, IUnitOfWork unitOfWork)
{
    public async Task<bool> HandleAsync(int ruleId, CancellationToken cancellationToken = default)
    {
        var rule = await store.GetAsync(ruleId, cancellationToken);
        if (rule is null) return false;
        store.Remove(rule);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

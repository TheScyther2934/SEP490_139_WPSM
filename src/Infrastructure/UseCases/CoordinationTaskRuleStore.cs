using Microsoft.EntityFrameworkCore;
using Application.UseCases.Configuration;
using Domain.Entities;
using Infrastructure.Persistence;

namespace Infrastructure.UseCases;

/// <summary>CoordinationTaskRules: Admin-configured rules that CoordinationPlan.EnsureTasksAsync reads instead of a hard-coded list.</summary>
public sealed class CoordinationTaskRuleStore(WpsmDbContext db) : ICoordinationTaskRuleStore
{
    public async Task<IReadOnlyList<CoordinationTaskRuleView>> GetViewsAsync(CancellationToken cancellationToken = default) =>
        await db.CoordinationTaskRules.AsNoTracking()
            .Join(db.ServiceCategories.AsNoTracking(), r => r.Category, c => c.Code, (r, c) => new { r, c.DisplayName })
            .OrderBy(x => x.r.Category).ThenBy(x => x.r.SortOrder).ThenBy(x => x.r.RuleId)
            .Select(x => new CoordinationTaskRuleView(x.r.RuleId, x.r.Category, x.DisplayName, x.r.SortOrder, x.r.TaskName, x.r.PerItem, x.r.Department,
                x.r.DayOffset, x.r.AtTime.HasValue ? x.r.AtTime.Value.ToString("HH:mm") : null, x.r.MinutesBeforeSlot, x.r.ProofRequired))
            .ToListAsync(cancellationToken);

    public Task<CoordinationTaskRule?> GetAsync(int ruleId, CancellationToken cancellationToken = default) =>
        db.CoordinationTaskRules.FirstOrDefaultAsync(x => x.RuleId == ruleId, cancellationToken);

    public Task<bool> CategoryExistsAsync(string category, CancellationToken cancellationToken = default) =>
        db.ServiceCategories.AnyAsync(x => x.Code == category, cancellationToken);

    public void Add(CoordinationTaskRule rule) => db.CoordinationTaskRules.Add(rule);

    public void Remove(CoordinationTaskRule rule) => db.CoordinationTaskRules.Remove(rule);
}

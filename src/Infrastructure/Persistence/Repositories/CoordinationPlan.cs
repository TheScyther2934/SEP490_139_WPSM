using Microsoft.EntityFrameworkCore;
using Domain.Entities;
using static Infrastructure.Persistence.Repositories.OperationsSupport;

namespace Infrastructure.Persistence.Repositories;

/// <summary>
/// Coordination tasks of an event, generated from the locked services once the event is locked and again when the
/// coordination sheet is frozen (new lines of confirmed addon contracts). Preparation tasks fall between the lock and the
/// event day (build the stage, receive the furniture...), the event-day timeline follows the slot start.
/// Every task can be completed with proof from the lock onwards. Generating twice adds nothing: each task has a SourceKey.
/// Preparation rules come from CoordinationTaskRules (Admin-configured, per service category), not a hard-coded list.
/// </summary>
public static class CoordinationPlan
{
    /// <summary>Adds the missing tasks of the project (not saved). Returns how many were added.</summary>
    public static async Task<int> EnsureTasksAsync(WpsmDbContext db, int projectId, CancellationToken cancellationToken)
    {
        var project = await db.WeddingProjects.AsNoTracking().AsSplitQuery()
            .Include(x => x.Slot)
            .Include(x => x.SpecItems).ThenInclude(x => x.CatalogItem)
            .Include(x => x.AddonContracts).ThenInclude(x => x.Items).ThenInclude(x => x.CatalogItem)
            .FirstAsync(x => x.ProjectId == projectId, cancellationToken);
        var existing = (await db.DayOfTasks.Where(x => x.ProjectId == projectId && x.SourceKey != null).Select(x => x.SourceKey!).ToListAsync(cancellationToken))
            .Concat(db.DayOfTasks.Local.Where(x => x.ProjectId == projectId && x.SourceKey != null).Select(x => x.SourceKey!))
            .ToHashSet();
        // Order fixes each rule's position within its category, which the SourceKey suffix depends on (see below).
        var rulesByCategory = (await db.CoordinationTaskRules.AsNoTracking()
                .OrderBy(x => x.Category).ThenBy(x => x.SortOrder).ThenBy(x => x.RuleId).ToListAsync(cancellationToken))
            .GroupBy(x => x.Category, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToArray(), StringComparer.OrdinalIgnoreCase);

        var slotStart = VnToUtc(project.EventDate, project.Slot.StartTime);
        var earliest = DateTime.UtcNow.AddHours(2);   // a sheet frozen late never starts with overdue tasks
        var added = 0;
        void Add(string key, string name, string department, DateTime deadline, bool proof)
        {
            if (!existing.Add(key)) return;
            db.DayOfTasks.Add(new DayOfTask
            {
                ProjectId = projectId, SourceKey = key, TaskName = name.Length > 200 ? name[..200] : name, Department = department,
                DeadlineTime = deadline < earliest && deadline < slotStart ? Min(earliest, slotStart) : deadline,
                Status = "Pending", PhotoRequired = proof
            });
            added++;
        }
        DateTime DeadlineOf(CoordinationTaskRule rule) => rule.AtTime is { } at
            ? VnToUtc(project.EventDate.AddDays(rule.DayOffset ?? 0), at)
            : slotStart.AddMinutes(-(rule.MinutesBeforeSlot ?? 0));

        var lines = project.SpecItems.OrderBy(x => x.SpecItemId).Select(x => (Key: $"spec:{x.SpecItemId}", x.CatalogItem.Category, x.CatalogItem.Name))
            .Concat(project.AddonContracts.Where(a => a.Status == "Confirmed").SelectMany(a => a.Items).OrderBy(x => x.AddonItemId)
                .Select(x => (Key: $"addon:{x.AddonItemId}", Category: x.CatalogItem?.Category ?? "", Name: x.CatalogItem?.Name ?? x.Description)))
            .ToList();
        foreach (var line in lines)
        {
            if (!rulesByCategory.TryGetValue(line.Category, out var rules)) continue;
            for (var i = 0; i < rules.Length; i++)
            {
                var rule = rules[i];
                var key = rule.PerItem ? $"{line.Key}:{i}" : $"cat:{line.Category}:{i}";
                Add(key, string.Format(rule.TaskName, line.Name), rule.Department, DeadlineOf(rule), rule.ProofRequired);
            }
        }
        for (var i = 0; i < DayOfTemplate.Length; i++)
        {
            var (offset, name, department, photo) = DayOfTemplate[i];
            Add($"dayof:{i}", name, department, slotStart.AddMinutes(offset), photo);
        }
        return added;
    }

    private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;
}

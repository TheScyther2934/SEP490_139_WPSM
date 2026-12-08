using Application.Persistence;
using Domain.Entities;
using Domain.Rules;
using Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

/// <summary>Reads of the stage-2 adjustment proposals, with the change of each line compared with the current services while pending.</summary>
public sealed class ServiceAdjustmentReads(WpsmDbContext db) : IServiceAdjustmentReads
{
    public async Task<IReadOnlyList<ServiceAdjustmentView>?> ListForEventAsync(string projectCode, int userId, string role, CancellationToken cancellationToken = default)
    {
        var query = db.WeddingProjects.AsNoTracking().Where(p => p.ProjectCode == projectCode.Trim());
        if (role == AccountPolicy.Customer) query = query.Where(p => p.CustomerId == userId);
        else if (role == AccountPolicy.Manager)
            query = query.Where(p => p.ManagerId == userId || p.ProjectManagers.Any(pm => pm.ManagerId == userId && pm.RemovedAt == null));
        else if (role is not (AccountPolicy.Admin or AccountPolicy.Accountant)) return null;
        var projectId = await query.Select(p => (int?)p.ProjectId).FirstOrDefaultAsync(cancellationToken);
        return projectId is null ? null : await ListAsync(projectId.Value, cancellationToken);
    }

    public async Task<IReadOnlyList<ServiceAdjustmentView>?> ListForCustomerAsync(int customerId, string? projectCode, CancellationToken cancellationToken = default)
    {
        // Same choice as the customer's event page: without a code the next active event, otherwise the latest one.
        var query = db.WeddingProjects.AsNoTracking().Where(p => p.CustomerId == customerId);
        var projectId = string.IsNullOrWhiteSpace(projectCode)
            ? await query.OrderBy(x => x.Status == EventStatus.Cancelled ? 2 : x.Status == EventStatus.Adjusting || x.Status == EventStatus.Locked ? 0 : 1)
                .ThenBy(x => x.EventDate).Select(p => (int?)p.ProjectId).FirstOrDefaultAsync(cancellationToken)
            : await query.Where(p => p.ProjectCode == projectCode.Trim()).Select(p => (int?)p.ProjectId).FirstOrDefaultAsync(cancellationToken);
        return projectId is null ? null : await ListAsync(projectId.Value, cancellationToken);
    }

    private async Task<IReadOnlyList<ServiceAdjustmentView>> ListAsync(int projectId, CancellationToken cancellationToken)
    {
        var rows = await db.ServiceAdjustments.AsNoTracking().Where(a => a.ProjectId == projectId).OrderByDescending(a => a.ProposedAt).ThenByDescending(a => a.ServiceAdjustmentId)
            .Take(50).ToListAsync(cancellationToken);
        if (rows.Count == 0) return [];
        var userIds = rows.Select(r => r.ProposedBy).Concat(rows.Where(r => r.RespondedBy != null).Select(r => r.RespondedBy!.Value)).Distinct().ToList();
        var names = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.UserId)).ToDictionaryAsync(u => u.UserId, u => u.FullName, cancellationToken);
        var current = await db.SpecItems.AsNoTracking().Where(s => s.ProjectId == projectId).Include(s => s.CatalogItem).ToListAsync(cancellationToken);
        return rows.Select(r => View(r, names, r.Status == ServiceAdjustmentStatus.Pending ? current : null)).ToList();
    }

    private static ServiceAdjustmentView View(ServiceAdjustment a, IReadOnlyDictionary<int, string> names, IReadOnlyList<SpecItem>? current)
    {
        var lines = a.ReadLines().Select(l =>
        {
            var now = current?.FirstOrDefault(s => s.CatalogItemId == l.CatalogItemId);
            var change = current is null ? "Same" : now is null ? "Added"
                : now.Quantity != l.Quantity || now.UnitPrice != l.UnitPrice || now.Description.Trim() != l.Description.Trim() ? "Changed" : "Same";
            return new ServiceAdjustmentLineView(l.CatalogItemId, l.Name, l.Description, l.Quantity, l.UnitPrice, l.LineTotal, change, now?.Quantity, now?.UnitPrice);
        }).ToList();
        if (current is not null)
            lines.AddRange(current.Where(s => lines.All(l => l.CatalogItemId != s.CatalogItemId)).Select(s =>
                new ServiceAdjustmentLineView(s.CatalogItemId, s.CatalogItem?.Name ?? s.Description, s.Description, 0, s.UnitPrice, 0, "Removed", s.Quantity, s.UnitPrice)));
        return new ServiceAdjustmentView(a.ServiceAdjustmentId, a.Status, a.NoteType, a.Note, a.TotalBefore, a.TotalAfter, names.GetValueOrDefault(a.ProposedBy, ""),
            a.ProposedAt, a.ExpiresOn, a.RespondedBy is { } by ? names.GetValueOrDefault(by) : null, a.RespondedAt, a.ResponseNote, lines);
    }
}

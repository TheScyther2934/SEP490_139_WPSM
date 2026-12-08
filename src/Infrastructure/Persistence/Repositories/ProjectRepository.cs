using Microsoft.EntityFrameworkCore;
using Application.Persistence;
using Domain.Rules;

namespace Infrastructure.Persistence.Repositories;

/// <summary>Events, read side: lists, details, access checks, halls with free slots, the deposit receipt. Signing and the deposit are use cases (Application/UseCases/EventBooking).</summary>
public sealed class ProjectRepository(WpsmDbContext db, ProjectReadModel readModel) : IProjectRepository
{
    public Task<bool> CanAccessAsync(string projectCode, int userId, string role, CancellationToken cancellationToken = default) =>
        db.WeddingProjects.AnyAsync(x => x.ProjectCode == projectCode &&
            (role == "Admin" || role == "Accountant" ||
             // A Manager also reaches a project it does not yet operate while a Handover to them is still Pending (I-042):
             // RequestHandover only moves ManagerId once accepted, so without this the target cannot open the page to accept or refuse it.
             role == "Manager" && (x.ManagerId == userId || x.ProjectManagers.Any(pm => pm.ManagerId == userId && pm.RemovedAt == null)
                || db.ManagerAssignments.Any(a => a.ProjectId == x.ProjectId && a.ManagerId == userId && a.Status == ManagerAssignmentStatus.Pending))
             || role == "Customer" && x.CustomerId == userId), cancellationToken);

    public async Task<IReadOnlyList<WeddingProjectView>> GetProjectsAsync(int? userId = null, string? role = null, CancellationToken cancellationToken = default)
    {
        var query = readModel.ProjectViewsQuery();
        if (role == "Customer") query = query.Where(x => x.CustomerId == userId);
        else if (role == "Manager") query = query.Where(x => x.ManagerId == userId || x.ProjectManagers.Any(pm => pm.ManagerId == userId && pm.RemovedAt == null)
            || db.ManagerAssignments.Any(a => a.ProjectId == x.ProjectId && a.ManagerId == userId && a.Status == ManagerAssignmentStatus.Pending));
        var projects = await query.OrderByDescending(x => x.CreatedAt).ToListAsync(cancellationToken);
        return await readModel.MapProjectsAsync(projects, cancellationToken);
    }

    public async Task<WeddingProjectView?> GetProjectAsync(string projectCode, CancellationToken cancellationToken = default)
    {
        var project = await readModel.ProjectViewsQuery().FirstOrDefaultAsync(x => x.ProjectCode == projectCode, cancellationToken);
        return project is null ? null : await readModel.MapProjectAsync(project, cancellationToken);
    }

    public async Task<IReadOnlyList<HallView>> GetHallsAsync(DateOnly? date, CancellationToken cancellationToken = default)
    {
        var halls = await db.Halls.AsNoTracking().Where(h => h.Status == "Active").OrderBy(h => h.Name)
            .Select(h => new HallView(h.HallId, h.Name, h.MinCapacity, h.MaxCapacity, h.BasePrice, h.Status,
                h.Slots.Select(s => new SlotView(s.SlotId, s.SlotName, s.StartTime, s.EndTime,
                    // Free = no event and no deposit request holding it (an issued contract draft holds its slot for 3 days).
                    date == null || (!s.WeddingProjects.Any(p => p.EventDate == date && p.Status != "Cancelled")
                        && !db.ContractDrafts.Any(d => d.SlotId == s.SlotId && d.EventDate == date && d.Status == "Issued")))).ToList(), 0, 0, null))
            .ToListAsync(cancellationToken);
        // Combos offered now (active, with at least one active service); the hall gets the one suggested for its size.
        var combos = await db.ServicePackages.AsNoTracking().Where(p => p.IsActive && p.Items.Any(i => i.CatalogItem.Status == "Active"))
            .Select(p => new { p.PackageId, p.SuggestedFromGuests, p.SortOrder }).ToListAsync(cancellationToken);
        return halls.Select(h =>
        {
            var (minTables, maxTables) = PackagePolicy.TableRange(h.MinCapacity, h.MaxCapacity);
            var suggested = PackagePolicy.Suggest(combos.Select(c => (c.PackageId, c.SuggestedFromGuests, c.SortOrder)), h.MaxCapacity);
            return h with { MinTables = minTables, MaxTables = maxTables, SuggestedPackageId = suggested };
        }).ToList();
    }

    public Task<StoredFileRef?> GetDepositReceiptAsync(string projectCode, CancellationToken cancellationToken = default) =>
        db.Payments.AsNoTracking()
            .Where(p => p.Project.ProjectCode == projectCode && p.PaymentType == "Deposit" && p.ReceiptFilePath != null)
            .Select(p => new StoredFileRef(p.ReceiptFilePath!, p.ReceiptContentType ?? "application/octet-stream", p.ReceiptFileName ?? "Dat_coc_" + projectCode))
            .FirstOrDefaultAsync(cancellationToken);
}

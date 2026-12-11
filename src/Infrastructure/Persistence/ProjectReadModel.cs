using Microsoft.EntityFrameworkCore;
using Application.Persistence;
using Domain.Rules;
using Domain.Services;
using Domain.Entities;

namespace Infrastructure.Persistence;

public sealed class ProjectReadModel(WpsmDbContext db)
{
    internal IQueryable<WeddingProject> ProjectViewsQuery() => db.WeddingProjects.AsNoTracking().AsSplitQuery()
        .Include(x => x.Customer).Include(x => x.Hall).Include(x => x.Slot).Include(x => x.Terms)
        .Include(x => x.SpecItems).ThenInclude(x => x.CatalogItem)
        .Include(x => x.AddonContracts).ThenInclude(a => a.Items)
        .Include(x => x.Beos)
        .Include(x => x.Complaints).Include(x => x.DayOfTasks)
        .Include(x => x.Payments);

    internal async Task<WeddingProjectView> MapProjectAsync(WeddingProject x, CancellationToken cancellationToken) =>
        (await MapProjectsAsync([x], cancellationToken))[0];

    /// <summary>Maps many events with a fixed number of queries (policy, credential emails, proof photos), not a few per event.</summary>
    internal async Task<IReadOnlyList<WeddingProjectView>> MapProjectsAsync(IReadOnlyList<WeddingProject> projects, CancellationToken cancellationToken)
    {
        if (projects.Count == 0) return [];
        var inForce = await EventFlowSupport.LoadPolicyAsync(db, cancellationToken);
        var projectIds = projects.Select(p => p.ProjectId).ToList();
        // Credentials go through the outbox only (JOB-07): the newest credentials email of each event.
        var credentialRows = await db.EmailOutbox.AsNoTracking()
            .Where(e => e.RelatedProjectId != null && projectIds.Contains(e.RelatedProjectId.Value) && e.Kind == "Credentials")
            .Select(e => new { ProjectId = e.RelatedProjectId!.Value, e.EmailId, e.Status }).ToListAsync(cancellationToken);
        var credentialByProject = credentialRows.GroupBy(e => e.ProjectId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(e => e.EmailId).First().Status);
        // Day-of tasks that have at least one proof photo (the photos are not part of ProjectViewsQuery).
        var taskIds = projects.SelectMany(p => p.DayOfTasks).Select(t => t.DayOfTaskId).ToList();
        var tasksWithPhoto = taskIds.Count == 0 ? [] : (await db.ExecutionPhotos.AsNoTracking()
            .Where(p => taskIds.Contains(p.DayOfTaskId)).Select(p => p.DayOfTaskId).Distinct().ToListAsync(cancellationToken)).ToHashSet();
        // Active allocations per event (Tài nguyên card/tab and the project list badge); one grouped query, not one per event.
        var allocationRows = await db.ResourceAllocations.AsNoTracking()
            .Where(a => projectIds.Contains(a.ProjectId) && a.Status != ResourceAllocationPolicy.Released)
            .Select(a => new
            {
                a.ProjectId,
                a.Status,
                PendingException = db.ExceptionRequests.Any(e => e.AllocationId == a.AllocationId && e.Status == ExceptionRequest.Pending)
            }).ToListAsync(cancellationToken);
        var allocationCounts = allocationRows.GroupBy(a => a.ProjectId).ToDictionary(g => g.Key, g => (
            Count: g.Count(),
            Pending: g.Count(a => a.Status == ResourceAllocationPolicy.PendingException
                || (a.Status == ResourceAllocationPolicy.Reserved && a.PendingException))));
        // An open settlement request freezes addons: the settlement amount/QR is already fixed, so no late addon confirmation.
        var openSettlementProjects = await db.PaymentRequests.AsNoTracking()
            .Where(r => r.ProjectId != null && projectIds.Contains(r.ProjectId.Value) && r.Kind == PaymentKinds.Settlement
                && (r.Status == PaymentRequestStatus.Draft || r.Status == PaymentRequestStatus.Issued || r.Status == PaymentRequestStatus.AwaitingApproval))
            .Select(r => r.ProjectId!.Value).Distinct().ToListAsync(cancellationToken);
        var openSettlementSet = openSettlementProjects.ToHashSet();
        var today = VietnamTime.GetVietnamToday();
        return projects.Select(x =>
        {
            var counts = allocationCounts.GetValueOrDefault(x.ProjectId);
            return Map(x, inForce, today, credentialByProject.GetValueOrDefault(x.ProjectId), tasksWithPhoto, counts.Count, counts.Pending,
                openSettlementSet.Contains(x.ProjectId));
        }).ToList();
    }

    private static WeddingProjectView Map(WeddingProject x, EventPolicy inForce, DateOnly today, string? emailOutboxStatus, HashSet<int> tasksWithPhoto,
        int resourceCount, int pendingResourceCount, bool hasOpenSettlementRequest)
    {
        var policy = EventTerms.PolicyOf(x.Terms, inForce);   // the policy this event was signed with
        var payments = x.Payments.OrderBy(p => p.PaymentType == PaymentKinds.Deposit ? 0 : 1)
            .Select(p => new PaymentView(p.PaymentType, p.Status, p.Amount ?? 0m, p.DueDate, p.PaidDate, p.ReceiptFilePath != null))
            .ToList();
        var paid = payments.Where(p => p.Status == "Paid").Sum(p => p.Amount);
        var depositStatus = payments.FirstOrDefault(p => p.Type == PaymentKinds.Deposit)?.Status ?? "Unknown";

        var spec = x.SpecItems.OrderBy(s => s.CatalogItem?.Category).ThenBy(s => s.CatalogItem?.Name)
            .Select(s => new SpecificationLineView(s.CatalogItemId, s.CatalogItem?.Name ?? "", WpsmCategoryNames.ToDisplay(s.CatalogItem?.Category ?? ""), s.Description,
                s.Quantity, s.CatalogItem?.Unit ?? "", s.UnitPrice, s.LineTotal ?? s.Quantity * s.UnitPrice)).ToList();
        var summary = spec.Count == 0 ? "Chưa có dịch vụ" : $"{spec.Count} dịch vụ";
        var guestCount = spec.FirstOrDefault(s => s.Category == "Ẩm thực")?.Quantity ?? 0;

        var confirmedAddons = x.AddonContracts.Where(a => a.Status == "Confirmed").Sum(a => a.Items.Sum(i => i.Quantity * i.UnitPrice));
        var pendingAddons = x.AddonContracts.Count(a => a.Status == "PendingCustomer");
        var slotTime = $"{x.Slot.StartTime:HH:mm} - {x.Slot.EndTime:HH:mm}";
        // Queued is shown as Pending; no credentials email means the customer already had an account.
        var credentialStatus = emailOutboxStatus switch { null => "ExistingAccount", "Queued" => "Pending", var status => status };

        return new WeddingProjectView(x.ProjectCode, x.Customer.FullName, x.Hall.Name, x.Slot.SlotName, x.EventDate,
            x.BaseContractValue, x.DepositAmount, x.Status,
            EventStageRules.CurrentStage(x.Status, x.EventDate, today), pendingAddons,
            x.Beos.OrderByDescending(b => b.Version).FirstOrDefault()?.Status ?? "Not started",
            x.Status == EventStatus.Cancelled ? 0 : Math.Max(0, x.CurrentTotal + confirmedAddons - paid),
            summary, guestCount, spec, x.LockedAt, depositStatus, slotTime, x.AddonContracts.Count)
        {
            StatusLabel = EventStatus.Label(x.Status),
            LockDate = EventStageRules.LockDate(x.EventDate, policy),
            SupplierDeadline = EventStageRules.SupplierDeadline(x.EventDate, policy),
            MinimumTotal = EventStageRules.MinimumTotal(x.BaseContractValue, policy),
            CanAdjust = EventStageRules.CanAdjust(x.Status, x.EventDate, today, policy),
            CanAddAddon = EventStageRules.CanAddAddon(x.Status) && !hasOpenSettlementRequest,
            HasOpenSettlementRequest = hasOpenSettlementRequest,
            ConfirmedAddonTotal = confirmedAddons,
            Stages = EventStageRules.Timeline(x.Status, x.EventDate, DateOnly.FromDateTime(x.CreatedAt), today, policy),
            CustomerEmail = x.Customer.Email,
            CustomerPhone = x.Customer.Phone ?? "",
            CurrentTotal = x.CurrentTotal,
            OpenComplaints = x.Complaints.Count(c => c.Status != "Resolved"),
            DayOfTotal = x.DayOfTasks.Count,
            DayOfCompleted = x.DayOfTasks.Count(t => t.Status == "Done"),
            DayOfOverdue = x.DayOfTasks.Count(t => t.Status == "Overdue"),
            DayOfMissingProof = x.DayOfTasks.Count(t => t.Status == "Done" && t.PhotoRequired && !tasksWithPhoto.Contains(t.DayOfTaskId)),
            Payments = payments,
            Addons = x.AddonContracts.OrderByDescending(a => a.CreatedAt)
                .Select(a => new ProjectModuleItem(a.AddonCode, a.Status, a.Title)).ToList(),
            Beos = x.Beos.OrderByDescending(b => b.Version).Select(b => new ProjectModuleItem($"Phiếu điều phối v{b.Version}", b.Status, b.Notes)).ToList(),
            Complaints = x.Complaints.Select(c => new ProjectModuleItem(c.ComplaintCode, c.Status, c.Description)).ToList(),
            DayOfTasks = x.DayOfTasks.OrderBy(t => t.DeadlineTime).Select(t => new ProjectModuleItem(t.TaskName, t.Status, t.DeadlineTime.ToString("dd/MM/yyyy HH:mm"))).ToList(),
            ResourceCount = resourceCount,
            PendingResourceCount = pendingResourceCount,
            Terms = EventFlowSupport.TermsView(x, inForce),
            CredentialEmailStatus = credentialStatus
        };
    }
}

using Microsoft.EntityFrameworkCore;
using Application.Persistence;
using Domain.Rules;
using Domain.Services;
using Domain.Entities;

namespace Infrastructure.Persistence.Repositories;

/// <summary>
/// Stage 3: once services are locked the operator books the outside suppliers and attaches evidence (transfer note,
/// invoice or contract). The checklist lists every locked service that needs a supplier; no purchase-order tracking.
/// Read only: attaching evidence is a use case (Application/UseCases/EventStages/AddSupplierEvidence).
/// </summary>
public sealed class SupplierEvidenceRepository(WpsmDbContext db, IFileService files) : ISupplierEvidenceRepository
{
    public async Task<SupplierBoardView?> GetBoardAsync(string eventCode, CancellationToken cancellationToken = default)
    {
        var p = await db.WeddingProjects.AsNoTracking().AsSplitQuery()
            .Include(x => x.SpecItems).ThenInclude(s => s.CatalogItem)
            .Include(x => x.AddonContracts).ThenInclude(a => a.Items).ThenInclude(i => i.CatalogItem)
            .Include(x => x.SupplierEvidences).ThenInclude(e => e.File)
            .Include(x => x.SupplierEvidences).ThenInclude(e => e.UploadedByNavigation)
            .FirstOrDefaultAsync(x => x.ProjectCode == eventCode, cancellationToken);
        if (p is null) return null;
        var policy = await EventFlowSupport.LoadEventPolicyAsync(db, p.ProjectId, cancellationToken);   // terms signed with
        var today = VietnamTime.GetVietnamToday();
        var deadline = EventStageRules.SupplierDeadline(p.EventDate, policy);
        var specLines = p.SpecItems.Where(s => s.CatalogItem.RequiresSupplier)
            .Select(s => new SupplierChecklistLine(s.SpecItemId, s.CatalogItem.Name, WpsmCategoryNames.ToDisplay(s.CatalogItem.Category),
                p.SupplierEvidences.Count(e => e.SpecItemId == s.SpecItemId)));
        // Services added through a confirmed addon contract (I-044): same negative-id convention BeoRepository uses for addon lines.
        var addonLines = p.AddonContracts.Where(a => a.Status == AddonContractPolicy.Confirmed).SelectMany(a => a.Items)
            .Where(i => i.CatalogItem is { RequiresSupplier: true })
            .Select(i => new SupplierChecklistLine(-i.AddonItemId, i.CatalogItem!.Name, WpsmCategoryNames.ToDisplay(i.CatalogItem!.Category),
                p.SupplierEvidences.Count(e => e.AddonItemId == i.AddonItemId)));
        var lines = specLines.Concat(addonLines).OrderBy(l => l.Category).ThenBy(l => l.ServiceName).ToList();
        var names = p.SpecItems.ToDictionary(s => (int)s.SpecItemId, s => s.CatalogItem.Name);
        foreach (var addon in p.AddonContracts.SelectMany(a => a.Items).Where(i => i.CatalogItem is not null))
            names[-addon.AddonItemId] = addon.CatalogItem!.Name;
        var evidences = p.SupplierEvidences.OrderByDescending(e => e.UploadedAt)
            .Select(e =>
            {
                var lineId = e.SpecItemId ?? (e.AddonItemId is int a ? -a : (int?)null);
                return new SupplierEvidenceView(e.EvidenceId, e.SupplierName, e.EvidenceType, lineId,
                    lineId is int id && names.TryGetValue(id, out var n) ? n : null, e.Note, e.FileId, e.File.OriginalName,
                    e.UploadedByNavigation.FullName, DateTime.SpecifyKind(e.UploadedAt, DateTimeKind.Utc));
            }).ToList();
        return new SupplierBoardView(p.ProjectCode, p.Status, EventStageRules.LockDate(p.EventDate, policy), deadline,
            p.Status is EventStatus.Locked or EventStatus.Completed, p.Status == EventStatus.Locked && today > deadline && lines.Any(l => l.EvidenceCount == 0),
            lines, evidences);
    }

    public async Task<(byte[] Content, string ContentType, string FileName)?> GetFileAsync(string eventCode, int evidenceId, CancellationToken cancellationToken = default)
    {
        var file = await db.SupplierEvidences.AsNoTracking().Where(e => e.EvidenceId == evidenceId && e.Project.ProjectCode == eventCode)
            .Select(e => e.File).FirstOrDefaultAsync(cancellationToken);
        if (file is null) return null;
        return await files.ReadAsync(file.StorageKey, cancellationToken) is { } content ? (content, file.ContentType, file.OriginalName) : null;
    }
}

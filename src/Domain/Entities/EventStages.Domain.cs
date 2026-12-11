using Domain.Rules;
using Domain.Services;

namespace Domain.Entities;

public partial class StageNote
{
    /// <summary>A note of the stage the event is in; an adjustment note also keeps the total before and after.</summary>
    public static StageNote Write(int projectId, int stage, string noteType, string content, int userId, DateTime nowUtc,
        decimal? valueBefore = null, decimal? valueAfter = null) => new()
    {
        ProjectId = projectId, Stage = (byte)stage, NoteType = noteType, Content = content,
        ValueBefore = valueBefore, ValueAfter = valueAfter, CreatedBy = userId, CreatedAt = nowUtc
    };
}

public partial class SupplierEvidence
{
    public static SupplierEvidence Attach(int projectId, int? specItemId, int? addonItemId, string supplier, string evidenceType, Guid fileId, string? note, int userId, DateTime nowUtc) => new()
    {
        ProjectId = projectId, SpecItemId = specItemId, AddonItemId = addonItemId, SupplierName = supplier, EvidenceType = evidenceType,
        FileId = fileId, Note = note, UploadedBy = userId, UploadedAt = nowUtc
    };
}

public partial class WeddingProject
{
    /// <summary>
    /// The customer cancels (reason checked by EventStagePolicy.ValidateCancel): the hall and slot are freed, addon contracts still
    /// waiting for the customer are cancelled, resource allocations are released. The deposit is kept. Needs AddonContracts and
    /// ResourceAllocations loaded.
    /// </summary>
    public void Cancel(int userId, string reason, DateTime nowUtc)
    {
        Status = EventStatus.Cancelled;
        CancelledAt = nowUtc;
        CancelledBy = userId;
        CancelReason = reason;
        foreach (var addon in AddonContracts.Where(a => a.Status == AddonContractPolicy.PendingCustomer))
        {
            addon.Status = AddonContractPolicy.Cancelled;
            addon.CancelledAt = nowUtc;
            addon.CancelReason = "Sự kiện đã hủy";
        }
        foreach (var allocation in ResourceAllocations.Where(a => a.Status != ResourceAllocationPolicy.Released)) allocation.Release();
    }

    /// <summary>
    /// Once the event is settled a request still waiting for the customer can no longer be confirmed, so it is cancelled with the
    /// settlement reason. Needs AddonContracts loaded. Returns the cancelled requests so the caller can tell the customer.
    /// </summary>
    public IReadOnlyList<AddonContract> CancelPendingAddons(string reason, DateTime nowUtc)
    {
        var pending = AddonContracts.Where(a => a.Status == AddonContractPolicy.PendingCustomer).ToList();
        foreach (var addon in pending)
        {
            addon.Status = AddonContractPolicy.Cancelled;
            addon.CancelledAt = nowUtc;
            addon.CancelReason = reason;
        }
        return pending;
    }

    /// <summary>
    /// Locked services booked from an outside supplier that still have no evidence, from the service list and from confirmed
    /// addon contracts (I-044). Needs SpecItems (with CatalogItem), AddonContracts.Items (with CatalogItem) and SupplierEvidences.
    /// </summary>
    public IReadOnlyList<string> ServicesMissingSupplierEvidence()
    {
        var fromSpec = SpecItems.Where(s => s.CatalogItem.RequiresSupplier && SupplierEvidences.All(e => e.SpecItemId != s.SpecItemId))
            .Select(s => s.CatalogItem.Name);
        var fromAddons = AddonContracts.Where(a => a.Status == AddonContractPolicy.Confirmed).SelectMany(a => a.Items)
            .Where(i => i.CatalogItem is { RequiresSupplier: true } && SupplierEvidences.All(e => e.AddonItemId != i.AddonItemId))
            .Select(i => i.CatalogItem!.Name);
        return fromSpec.Concat(fromAddons).ToList();
    }

    /// <summary>
    /// Stage 2: the service lines become exactly the adjusted ones (checked by EventStagePolicy) and the total follows. Needs SpecItems
    /// loaded. Returns the lines dropped from the contract, for the store to delete.
    /// </summary>
    public IReadOnlyList<SpecItem> AdjustServices(IReadOnlyList<AdjustedLine> lines)
    {
        var wanted = lines.Select(x => x.CatalogItemId).ToHashSet();
        var dropped = SpecItems.Where(x => !wanted.Contains(x.CatalogItemId)).ToList();
        foreach (var line in dropped) SpecItems.Remove(line);
        foreach (var item in lines)
        {
            var line = SpecItems.FirstOrDefault(x => x.CatalogItemId == item.CatalogItemId);
            if (line is null)
                SpecItems.Add(new SpecItem { ProjectId = ProjectId, CatalogItemId = item.CatalogItemId, Description = item.Description.Trim(),
                    Quantity = item.Quantity, UnitPrice = item.UnitPrice });
            else
            {
                line.Description = item.Description.Trim();
                line.Quantity = item.Quantity;
                line.UnitPrice = item.UnitPrice;
            }
        }
        CurrentTotal = lines.Sum(i => i.Quantity * i.UnitPrice);
        return dropped;
    }
}

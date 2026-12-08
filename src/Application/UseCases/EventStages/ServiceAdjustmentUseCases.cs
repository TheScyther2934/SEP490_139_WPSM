using Application.Persistence;
using Domain.Entities;
using Domain.Rules;
using Domain.Services;

namespace Application.UseCases.EventStages;

/// <summary>Data access of the stage-2 adjustment proposals; implemented in Infrastructure. Entities come back tracked.</summary>
public interface IServiceAdjustmentStore
{
    Task<ServiceAdjustment?> GetPendingAsync(int projectId, CancellationToken cancellationToken = default);
    /// <summary>The proposal with its event (service lines and signed terms); null when none.</summary>
    Task<ServiceAdjustment?> GetWithEventAsync(int adjustmentId, CancellationToken cancellationToken = default);
    void Add(ServiceAdjustment adjustment);
}

/// <summary>Who hears about a proposal (staged, saved by the use case; email through the outbox).</summary>
public interface IServiceAdjustmentMessages
{
    /// <summary>The customer: a proposal to confirm before the lock date.</summary>
    Task ProposedAsync(WeddingProject project, ServiceAdjustment adjustment, CancellationToken cancellationToken = default);
    /// <summary>The customer: the operator withdrew the proposal.</summary>
    Task WithdrawnAsync(WeddingProject project, ServiceAdjustment adjustment, CancellationToken cancellationToken = default);
    /// <summary>The operators and every Accountant: the event total moved from TotalBefore to TotalAfter.</summary>
    Task ConfirmedAsync(WeddingProject project, ServiceAdjustment adjustment, CancellationToken cancellationToken = default);
    /// <summary>The operators: refused, with the customer's reason.</summary>
    Task RejectedAsync(WeddingProject project, ServiceAdjustment adjustment, CancellationToken cancellationToken = default);
}

/// <summary>What an adjustment must respect, when proposed and again when confirmed: services offered, prices in frame, total above the floor.</summary>
internal static class AdjustmentChecks
{
    public static async Task<IReadOnlyDictionary<int, (string Name, bool Active)>> CheckAsync(IEventWorkStore store, WeddingProject project,
        IReadOnlyList<AdjustedLine> lines, EventPolicy policy, DateOnly today, CancellationToken cancellationToken)
    {
        var ids = lines.Select(x => x.CatalogItemId).Distinct().ToArray();
        var services = await store.GetServicesAsync(ids, cancellationToken);
        EventStagePolicy.EnsureServicesAvailable(ids, project.SpecItems.Select(s => s.CatalogItemId).ToHashSet(), services.ToDictionary(x => x.Key, x => x.Value.Active));
        var frames = await store.GetFramesInForceAsync(ids, today, cancellationToken);
        var signedPrices = project.SpecItems.GroupBy(s => s.CatalogItemId).ToDictionary(g => g.Key, g => g.First().UnitPrice);
        foreach (var line in lines)
            EventStagePolicy.EnsureWithinFrame(services[line.CatalogItemId].Name, line.UnitPrice,
                frames.TryGetValue(line.CatalogItemId, out var f) ? f.Min : null, frames.TryGetValue(line.CatalogItemId, out var g) ? g.Max : null,
                signedPrices.TryGetValue(line.CatalogItemId, out var signed) ? signed : null);
        EventStagePolicy.EnsureAboveFloor(project.BaseContractValue, lines.Sum(i => i.Quantity * i.UnitPrice), policy);
        return services;
    }

    public static IReadOnlyList<AdjustedLine> Current(WeddingProject project) =>
        project.SpecItems.Select(s => new AdjustedLine(s.CatalogItemId, s.Description, s.Quantity, s.UnitPrice)).ToList();
}

/// <summary>
/// Use case (stage 2, M-06): the customer asks for changes, the operator proposes the new service lines with a note before the lock date.
/// Nothing changes until the customer confirms; a pending proposal is replaced by the new one. Prices stay in their frames and the total
/// stays above the floor of the signed value.
/// </summary>
public sealed class ProposeServiceAdjustment(IEventWorkStore work, IServiceAdjustmentStore store, IServiceAdjustmentMessages messages, IProjectRepository reads,
    IUnitOfWork unitOfWork)
{
    public async Task<WeddingProjectView?> HandleAsync(string projectCode, int managerId, SpecificationCommand command, CancellationToken cancellationToken = default)
    {
        var project = await work.GetOperatedEventWithServicesAsync(projectCode, managerId, cancellationToken);
        if (project is null) return null;
        // The lock date and the decrease floor come from the terms the event was signed with.
        var policy = EventTerms.PolicyOf(project.Terms, await work.GetPolicyAsync(cancellationToken));
        var today = VietnamTime.GetVietnamToday();
        EventStagePolicy.EnsureCanAdjust(project.Status, project.EventDate, today, policy);
        var lines = command.Items?.Select(i => new AdjustedLine(i.CatalogItemId, i.Description, i.Quantity, i.UnitPrice)).ToList();
        var (note, noteType) = EventStagePolicy.ValidateAdjustment(lines, command.Note, command.NoteType);
        var services = await AdjustmentChecks.CheckAsync(work, project, lines!, policy, today, cancellationToken);
        ServiceAdjustmentPolicy.EnsureChanges(AdjustmentChecks.Current(project), lines!);

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var now = DateTime.UtcNow;
        // One pending proposal per event (UX_ServiceAdjustments_Pending): the old one is closed and saved first.
        if (await store.GetPendingAsync(project.ProjectId, cancellationToken) is { } pending)
        {
            pending.Withdraw(managerId, "Thay bằng đề xuất mới.", now);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        var proposal = ServiceAdjustment.Propose(project.ProjectId,
            lines!.Select(l => new ProposedLine(l.CatalogItemId, services[l.CatalogItemId].Name, l.Description.Trim(), l.Quantity, l.UnitPrice)).ToList(),
            noteType, note, project.CurrentTotal, managerId, now, EventStageRules.LockDate(project.EventDate, policy));
        store.Add(proposal);
        await messages.ProposedAsync(project, proposal, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await reads.GetProjectAsync(projectCode, cancellationToken);
    }
}

/// <summary>Use case: the operator withdraws the pending proposal (the customer changed their mind before answering). The customer is told.</summary>
public sealed class WithdrawServiceAdjustment(IEventWorkStore work, IServiceAdjustmentStore store, IServiceAdjustmentMessages messages, IUnitOfWork unitOfWork)
{
    public async Task<bool> HandleAsync(string projectCode, int managerId, CancellationToken cancellationToken = default)
    {
        var project = await work.GetOperatedEventWithServicesAsync(projectCode, managerId, cancellationToken);
        if (project is null) return false;
        var pending = await store.GetPendingAsync(project.ProjectId, cancellationToken) ?? throw new BusinessRuleException("Không có đề xuất nào đang chờ khách xác nhận.");
        pending.Withdraw(managerId, "Người phụ trách rút lại đề xuất.", DateTime.UtcNow);
        await messages.WithdrawnAsync(project, pending, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

/// <summary>
/// Use case (customer): confirm the pending proposal. Checked again (lock date, services still offered, prices in frame, floor); then the
/// service lines become the proposed ones, a stage note keeps the totals before and after, the operators and the Accountants are told.
/// A proposal answered on or after the lock date has expired.
/// </summary>
public sealed class ConfirmServiceAdjustment(IEventWorkStore work, IServiceAdjustmentStore store, IServiceAdjustmentMessages messages, IUnitOfWork unitOfWork)
{
    public async Task<bool> HandleAsync(int adjustmentId, int customerId, CancellationToken cancellationToken = default)
    {
        var adjustment = await store.GetWithEventAsync(adjustmentId, cancellationToken);
        if (adjustment?.Project is not { } project || project.CustomerId != customerId) return false;
        ServiceAdjustmentPolicy.EnsurePending(adjustment.Status);
        var now = DateTime.UtcNow;
        var today = VietnamTime.GetVietnamToday();
        var policy = EventTerms.PolicyOf(project.Terms, await work.GetPolicyAsync(cancellationToken));
        if (ServiceAdjustmentPolicy.IsExpired(adjustment.ExpiresOn, today) || !EventStageRules.CanAdjust(project.Status, project.EventDate, today, policy))
        {
            adjustment.Expire(now);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            throw new BusinessRuleException("Đề xuất đã hết hiệu lực vì dịch vụ đã khóa. Liên hệ người phụ trách để làm hợp đồng phát sinh nếu cần.");
        }
        var lines = adjustment.ToAdjustedLines();
        await AdjustmentChecks.CheckAsync(work, project, lines, policy, today, cancellationToken);

        var before = project.CurrentTotal;
        foreach (var dropped in project.AdjustServices(lines)) work.Remove(dropped);
        work.Add(StageNote.Write(project.ProjectId, EventStageRules.Adjusting, adjustment.NoteType, $"{adjustment.Note} (khách đã xác nhận)", adjustment.ProposedBy, now,
            before, project.CurrentTotal));
        adjustment.Confirm(customerId, now);
        await messages.ConfirmedAsync(project, adjustment, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

/// <summary>Use case (customer): refuse the pending proposal with a reason; nothing changes, the operators are told.</summary>
public sealed class RejectServiceAdjustment(IServiceAdjustmentStore store, IServiceAdjustmentMessages messages, IUnitOfWork unitOfWork)
{
    public async Task<bool> HandleAsync(int adjustmentId, int customerId, string? reason, CancellationToken cancellationToken = default)
    {
        var adjustment = await store.GetWithEventAsync(adjustmentId, cancellationToken);
        if (adjustment?.Project is not { } project || project.CustomerId != customerId) return false;
        var text = ServiceAdjustmentPolicy.EnsureRejectReason(reason);
        adjustment.Reject(customerId, text, DateTime.UtcNow);
        await messages.RejectedAsync(project, adjustment, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

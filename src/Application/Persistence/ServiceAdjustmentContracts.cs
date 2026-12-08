namespace Application.Persistence;

/// <summary>One line of a proposal. Change (pending proposals only): Added, Removed, Changed or Same compared with the current services.</summary>
public sealed record ServiceAdjustmentLineView(int CatalogItemId, string Name, string Description, int Quantity, decimal UnitPrice, decimal LineTotal, string Change,
    int? CurrentQuantity, decimal? CurrentUnitPrice);

/// <summary>A stage-2 adjustment proposal as the operator, the customer and the office read it.</summary>
public sealed record ServiceAdjustmentView(int Id, string Status, string NoteType, string Note, decimal TotalBefore, decimal TotalAfter, string ProposedByName,
    DateTime ProposedAt, DateOnly ExpiresOn, string? RespondedByName, DateTime? RespondedAt, string? ResponseNote, IReadOnlyList<ServiceAdjustmentLineView> Lines);

public interface IServiceAdjustmentReads
{
    /// <summary>
    /// Proposals of an event, newest first. Scoped like the event: the customer their own, a Manager an event they operate or watch, office every
    /// event. Null when the event is not found for this user.
    /// </summary>
    Task<IReadOnlyList<ServiceAdjustmentView>?> ListForEventAsync(string projectCode, int userId, string role, CancellationToken cancellationToken = default);
    /// <summary>The customer's events: proposals of the current (or given) event.</summary>
    Task<IReadOnlyList<ServiceAdjustmentView>?> ListForCustomerAsync(int customerId, string? projectCode, CancellationToken cancellationToken = default);
}

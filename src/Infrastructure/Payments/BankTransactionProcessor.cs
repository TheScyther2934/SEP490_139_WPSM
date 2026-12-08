using Application.UseCases.ContractDrafts;
using Application.UseCases.Payments;
using Application.UseCases.Settlement;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Payments;

/// <summary>
/// After a bank transaction is stored (webhook or reconciliation): match it, then create the event of a paid deposit or settle the event of a
/// paid settlement request. Each step runs in its own scope (and DbContext), so a later failure never undoes the matched payment: it is logged
/// and the Accountant finishes by hand.
/// </summary>
public sealed class BankTransactionProcessor(IServiceScopeFactory scopes, ILogger<BankTransactionProcessor> logger)
{
    public async Task<MatchResult> ProcessAsync(int transactionId, string? correlationId, CancellationToken cancellationToken = default)
    {
        var paid = MatchResult.None;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            paid = await scope.ServiceProvider.GetRequiredService<MatchBankTransaction>().HandleAsync(transactionId, correlationId, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Stays Pending: the next reconciliation (or a person) matches it.
            logger.LogError(ex, "Bank transaction {Id} saved but not matched.", transactionId);
        }
        if (paid.PaidDraftId is { } draftId) await CreateEventAsync(draftId, cancellationToken);
        if (paid.PaidSettlementRequestId is { } requestId) await CompleteSettlementAsync(requestId, cancellationToken);
        return paid;
    }

    /// <summary>Transfer from home: the deposit is paid and the signed contract was stored at issue, so the event is created now.</summary>
    private async Task CreateEventAsync(int draftId, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ConvertPaidDeposit>().HandleAsync(draftId, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Deposit of contract draft {DraftId} paid but the event was not created.", draftId);
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<RecordAutoConvertFailure>().HandleAsync(draftId,
                    ex is Domain.Rules.BusinessRuleException ? ex.Message : "lỗi hệ thống khi tạo sự kiện", cancellationToken);
            }
            catch (Exception logEx) when (logEx is not OperationCanceledException) { logger.LogError(logEx, "Auto-convert failure of draft {DraftId} not logged.", draftId); }
        }
    }

    /// <summary>A settlement request was paid by transfer: the event is settled now.</summary>
    private async Task CompleteSettlementAsync(int requestId, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<CompletePaidSettlement>().HandleAsync(requestId, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Settlement request {RequestId} paid but the event was not settled.", requestId);
        }
    }
}

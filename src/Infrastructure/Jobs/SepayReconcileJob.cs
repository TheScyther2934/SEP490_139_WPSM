using Application.UseCases.Payments;
using Infrastructure.Payments;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Jobs;

/// <summary>Every hour: ask SePay for the last 48 hours, store what the webhook missed and match it (payment flow step 3).</summary>
public sealed class SepayReconcileJob(ReconcileSepay reconcile, BankTransactionProcessor processor, ILogger<SepayReconcileJob> logger)
{
    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        var correlationId = $"reconcile-{DateTime.UtcNow:yyyyMMddHHmmss}";
        var report = await reconcile.HandleAsync(byPerson: false, correlationId, cancellationToken);
        foreach (var id in report.ToMatch) await processor.ProcessAsync(id, correlationId, cancellationToken);
        if (report.Error is not null) logger.LogWarning("SePay reconciliation could not ask SePay: {Error}", report.Error);
        else if (report.Added > 0 || report.ToMatch.Count > 0)
            logger.LogInformation("SePay reconciliation: {Added} missed transaction(s) stored, {Matched} matched.", report.Added, report.ToMatch.Count);
    }
}

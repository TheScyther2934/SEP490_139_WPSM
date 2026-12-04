using Application.UseCases.ContractDrafts;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Jobs;

/// <summary>
/// Every 15 minutes: customers transferring from home with less than a day left are reminded once; deposit requests past their hall hold
/// (end of day at the counter, the policy's days from home) and the grace period are cancelled and their slot freed.
/// </summary>
public sealed class ExpireDepositRequestsJob(RemindDepositTransfers remind, ExpireDepositRequests expire, ILogger<ExpireDepositRequestsJob> logger)
{
    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        var reminded = await remind.HandleAsync(cancellationToken);
        if (reminded > 0) logger.LogInformation("Deposit requests: {Reminded} customer(s) reminded to transfer the deposit.", reminded);
        var expired = await expire.HandleAsync(cancellationToken);
        if (expired > 0) logger.LogInformation("Deposit requests: {Expired} expired request(s) cancelled, hall slots freed.", expired);
    }
}

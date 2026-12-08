using Application.UseCases.Assignments;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Jobs;

/// <summary>Every 15 minutes: requests to take an event not answered within 24 hours expire and the Accountants (or the Manager handing over) are told.</summary>
public sealed class ManagerAssignmentJob(ExpireManagerAssignments expire, ILogger<ManagerAssignmentJob> logger)
{
    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        var count = await expire.HandleAsync(cancellationToken);
        if (count > 0) logger.LogInformation("Manager assignments: {Count} request(s) expired after 24 hours.", count);
    }
}

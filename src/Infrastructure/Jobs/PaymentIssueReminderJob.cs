using Application.UseCases.Payments;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Jobs;

/// <summary>Every hour: critical payment issues still open after 24 hours are reminded to every Accountant (at most once a day each).</summary>
public sealed class PaymentIssueReminderJob(RemindCriticalPaymentIssues remind, ILogger<PaymentIssueReminderJob> logger)
{
    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        var count = await remind.HandleAsync(cancellationToken);
        if (count > 0) logger.LogInformation("Payment issues: {Count} critical issue(s) reminded to the accountants.", count);
    }
}

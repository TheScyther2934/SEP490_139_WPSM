using System.Security.Claims;
using Application.UseCases.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace API.Hubs;

/// <summary>
/// Real-time payment events (no polling): a deposit paid, a transfer matched, a payment problem, an event created from a paid deposit.
/// Accountants and Admins get every event; a customer only those of the contracts made for their account (transfer from home); a Manager
/// those of the contracts they will operate. The browser connects with its access token (?access_token=, read in OnMessageReceived) and
/// reloads what it shows when an event arrives.
/// </summary>
[Authorize(Roles = "Admin,Accountant,Customer,Manager")]
public sealed class PaymentHub : Hub
{
    public const string Path = "/hubs/payments";
    public const string PaymentChanged = "paymentChanged";
    public const string Accountants = "accountants";

    public static string UserGroup(int userId) => $"user:{userId}";

    public override async Task OnConnectedAsync()
    {
        var user = Context.User;
        // The accountants act on payments; the Admin reads the same screens, so both follow them live.
        if (user?.IsInRole("Accountant") == true || user?.IsInRole("Admin") == true) await Groups.AddToGroupAsync(Context.ConnectionId, Accountants);
        if (int.TryParse(user?.FindFirstValue(ClaimTypes.NameIdentifier) ?? user?.FindFirstValue("sub"), out var userId))
            await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(userId));
        await base.OnConnectedAsync();
    }
}

public sealed class SignalRPaymentNotifier(IHubContext<PaymentHub> hub, ILogger<SignalRPaymentNotifier> logger) : IPaymentNotifier
{
    public async Task PaymentChangedAsync(PaymentChange change, CancellationToken cancellationToken = default)
    {
        // A screen that misses the push still shows the truth on its next load: never fail the payment because of it.
        try
        {
            var groups = new List<string> { PaymentHub.Accountants };
            if (change.CustomerUserId is { } customerId) groups.Add(PaymentHub.UserGroup(customerId));
            if (change.ManagerId is { } managerId) groups.Add(PaymentHub.UserGroup(managerId));
            await hub.Clients.Groups(groups).SendAsync(PaymentHub.PaymentChanged, change, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { logger.LogWarning(ex, "Payment event not pushed."); }
    }
}

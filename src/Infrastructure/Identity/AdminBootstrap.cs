using Domain.Rules;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Identity;

/// <summary>
/// The first Admin. While no active Admin exists, the active Accountant account whose email is configured (Wpsm:AdminEmail, formerly
/// Wpsm:SuperAdminEmail) becomes Admin. Once one exists the setting does nothing, so it cannot create extra Admins behind the Admin's back;
/// later ones are made from the account screen. Runs at every start (L-19): idempotent, logs and skips instead of stopping the API.
/// </summary>
public static class AdminBootstrap
{
    public static async Task EnsureAsync(WpsmDbContext db, string? email, ILogger logger, CancellationToken cancellationToken = default)
    {
        if (await db.Users.AnyAsync(u => u.Role == AccountPolicy.Admin && u.Status == "Active", cancellationToken)) return;
        var address = email?.Trim();
        if (string.IsNullOrEmpty(address))
        {
            logger.LogWarning("No active Admin. Set Wpsm__AdminEmail to the email of an Accountant account and restart to promote it.");
            return;
        }
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == address, cancellationToken);
        if (user is null || user.Role != AccountPolicy.Accountant || user.Status != "Active")
        {
            logger.LogWarning("Wpsm__AdminEmail does not match an active Accountant account; no Admin was promoted.");
            return;
        }
        user.Role = AccountPolicy.Admin;
        await db.SaveChangesAsync(cancellationToken);
        logger.LogWarning("Promoted Accountant account {UserId} to Admin (Wpsm__AdminEmail).", user.UserId);
    }
}

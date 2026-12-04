using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Identity;

/// <summary>
/// The first Super Admin. While no active Super Admin exists, the active Admin account whose email is configured (Wpsm:SuperAdminEmail)
/// is promoted. Once one exists the setting does nothing, so it cannot create extra Super Admins behind the Super Admin's back; later ones
/// are granted from the account screen. Runs at every start (L-19): idempotent, logs and skips instead of stopping the API.
/// </summary>
public static class SuperAdminBootstrap
{
    public static async Task EnsureAsync(WpsmDbContext db, string? email, ILogger logger, CancellationToken cancellationToken = default)
    {
        if (await db.Users.AnyAsync(u => u.IsSuperAdmin && u.Role == "Admin" && u.Status == "Active", cancellationToken)) return;
        var address = email?.Trim();
        if (string.IsNullOrEmpty(address))
        {
            logger.LogWarning("No active Super Admin. Set Wpsm__SuperAdminEmail to the email of an Admin account and restart to promote it.");
            return;
        }
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == address, cancellationToken);
        if (user is null || user.Role != "Admin" || user.Status != "Active")
        {
            logger.LogWarning("Wpsm__SuperAdminEmail does not match an active Admin account; no Super Admin was promoted.");
            return;
        }
        user.SetSuperAdmin(true);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogWarning("Promoted Admin account {UserId} to Super Admin (Wpsm__SuperAdminEmail).", user.UserId);
    }
}

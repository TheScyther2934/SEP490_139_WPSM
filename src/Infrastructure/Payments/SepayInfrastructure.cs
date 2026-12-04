using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Application.UseCases.Payments;
using Domain.Rules;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Infrastructure.Payments;

/// <summary>
/// AES-256-GCM with the master key Payments:SecretsKey (32 bytes, base64) from the configuration. Every API of the team shares the database,
/// so the key must be the same everywhere; ASP.NET Data Protection keeps its key ring per machine and would not work here. A database leak
/// alone does not reveal the secrets. Stored form: "v1:" + base64(nonce 12 | tag 16 | ciphertext).
/// </summary>
public sealed class AesGcmSecretProtector : ISecretProtector
{
    private const string Prefix = "v1:";
    private readonly byte[]? _key;

    public AesGcmSecretProtector(IConfiguration configuration)
    {
        var configured = configuration["Payments:SecretsKey"]?.Trim();
        if (string.IsNullOrEmpty(configured)) return;
        try
        {
            var key = Convert.FromBase64String(configured);
            if (key.Length == 32) _key = key;
        }
        catch (FormatException) { /* not ready: saving secrets from the screen is refused with a clear message */ }
    }

    public bool IsReady => _key is not null;

    public string Protect(string plain)
    {
        if (_key is null) throw new InvalidOperationException("Payments:SecretsKey is not configured.");
        var nonce = RandomNumberGenerator.GetBytes(12);
        var plainBytes = Encoding.UTF8.GetBytes(plain);
        var cipher = new byte[plainBytes.Length];
        var tag = new byte[16];
        using (var aes = new AesGcm(_key, 16)) aes.Encrypt(nonce, plainBytes, cipher, tag);
        return Prefix + Convert.ToBase64String([.. nonce, .. tag, .. cipher]);
    }

    public string? Unprotect(string stored)
    {
        if (_key is null || !stored.StartsWith(Prefix, StringComparison.Ordinal)) return null;
        try
        {
            var bytes = Convert.FromBase64String(stored[Prefix.Length..]);
            if (bytes.Length < 29) return null;
            var plain = new byte[bytes.Length - 28];
            using var aes = new AesGcm(_key, 16);
            aes.Decrypt(bytes.AsSpan(0, 12), bytes.AsSpan(28), bytes.AsSpan(12, 16), plain);
            return Encoding.UTF8.GetString(plain);
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException) { return null; }
    }
}

/// <summary>SePay secrets in SystemSettings (encrypted); the configuration (Sepay:ApiToken, Sepay:WebhookSecret) is the fallback.</summary>
public sealed class SepaySettingsStore(WpsmDbContext db, ISecretProtector protector, IConfiguration configuration) : ISepaySettingsStore
{
    public const string TokenKey = "Sepay.ApiToken";
    public const string WebhookSecretKey = "Sepay.WebhookSecret";

    public async Task<SepayCredentials> GetAsync(CancellationToken cancellationToken = default)
    {
        var rows = await db.SystemSettings.AsNoTracking().Where(s => s.SettingKey == TokenKey || s.SettingKey == WebhookSecretKey).ToListAsync(cancellationToken);
        var tokenRow = rows.FirstOrDefault(r => r.SettingKey == TokenKey);
        var secretRow = rows.FirstOrDefault(r => r.SettingKey == WebhookSecretKey);
        var storedToken = tokenRow is null ? null : protector.Unprotect(tokenRow.SettingValue);
        var storedSecret = secretRow is null ? null : protector.Unprotect(secretRow.SettingValue);
        var envToken = Clean(configuration["Sepay:ApiToken"]);
        var envSecret = Clean(configuration["Sepay:WebhookSecret"]);
        var latest = rows.Where(r => r.UpdatedBy != null).OrderByDescending(r => r.UpdatedAt).FirstOrDefault();
        var by = latest?.UpdatedBy is { } id ? await db.Users.AsNoTracking().Where(u => u.UserId == id).Select(u => u.FullName).FirstOrDefaultAsync(cancellationToken) : null;
        return new SepayCredentials(
            storedToken ?? envToken,
            storedSecret ?? envSecret,
            storedToken is not null ? "Screen" : envToken is not null ? "Env" : "None",
            storedSecret is not null ? "Screen" : envSecret is not null ? "Env" : "None",
            (tokenRow is not null && storedToken is null) || (secretRow is not null && storedSecret is null),
            latest is null ? null : DateTime.SpecifyKind(latest.UpdatedAt, DateTimeKind.Utc),
            by);
    }

    public async Task StageAsync(string? apiTokenCipher, string? webhookSecretCipher, int superAdminId, CancellationToken cancellationToken = default)
    {
        if (apiTokenCipher is not null) await Upsert(TokenKey, apiTokenCipher, superAdminId, cancellationToken);
        if (webhookSecretCipher is not null) await Upsert(WebhookSecretKey, webhookSecretCipher, superAdminId, cancellationToken);
    }

    private async Task Upsert(string key, string value, int userId, CancellationToken cancellationToken)
    {
        var row = await db.SystemSettings.SingleOrDefaultAsync(s => s.SettingKey == key, cancellationToken);
        if (row is null) db.SystemSettings.Add(row = new Domain.Entities.SystemSetting { SettingKey = key });
        row.SettingValue = value;
        row.UpdatedBy = userId;
        row.UpdatedAt = DateTime.UtcNow;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>SePay user API v2 (https://userapi.sepay.vn/v2), Bearer token. Read-only calls; 10 s timeout.</summary>
public sealed class SepayClient(HttpClient http) : ISepayClient
{
    public const string BaseAddress = "https://userapi.sepay.vn/v2/";

    public async Task<IReadOnlyList<SepayLinkedAccount>> GetLinkedAccountsAsync(string apiToken, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "bank-accounts?per_page=100");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiToken);
        HttpResponseMessage response;
        try { response = await http.SendAsync(request, cancellationToken); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new SepayUnavailableException("SePay could not be reached.");
        }
        using (response)
        {
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                throw new SepayUnavailableException("SePay rejected the token.", tokenRejected: true);
            if (!response.IsSuccessStatusCode) throw new SepayUnavailableException($"SePay answered {(int)response.StatusCode}.");
            using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            if (!json.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
                throw new SepayUnavailableException("Unexpected SePay answer.");
            return data.EnumerateArray().Select(a => new SepayLinkedAccount(
                Text(a, "bank_bin"), Text(a, "bank_short_name"), Text(a, "account_number"), Text(a, "account_holder_name"),
                Text(a, "active") is "1" or "true" or "True", a.TryGetProperty("label", out var l) && l.ValueKind == JsonValueKind.String ? l.GetString() : null)).ToList();
        }
    }

    private static string Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) ? v.ValueKind switch
        {
            JsonValueKind.String => v.GetString() ?? "",
            JsonValueKind.Number => v.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => ""
        } : "";
}

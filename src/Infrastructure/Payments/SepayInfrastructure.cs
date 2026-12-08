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

    /// <summary>
    /// GET transactions?account_number=…&transaction_date_min=… (Vietnam time), 100 per page, at most 5 pages. Money in is amount_in, money out
    /// amount_out; the item is kept as received in Raw. Field names follow the SePay user API (checked against the webhook fields, not yet
    /// against a live account).
    /// </summary>
    public async Task<IReadOnlyList<SepayTransaction>> GetTransactionsAsync(string apiToken, string accountNumber, DateTime sinceUtc, CancellationToken cancellationToken = default)
    {
        var since = Domain.Services.VietnamTime.ConvertUtcToVietnam(sinceUtc).ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
        var result = new List<SepayTransaction>();
        for (var page = 1; page <= 5; page++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get,
                $"transactions?account_number={Uri.EscapeDataString(accountNumber)}&transaction_date_min={Uri.EscapeDataString(since)}&per_page=100&page={page}");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiToken);
            using var json = await SendAsync(request, cancellationToken);
            if (!json.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
                throw new SepayUnavailableException("Unexpected SePay answer.");
            foreach (var t in data.EnumerateArray())
            {
                var amountIn = Number(t, "amount_in") ?? 0;
                var amountOut = Number(t, "amount_out") ?? 0;
                var id = Text(t, "id");
                if (id.Length == 0 || (amountIn <= 0 && amountOut <= 0)) continue;
                result.Add(new SepayTransaction(id, Opt(t, "bank_brand_name") ?? Opt(t, "gateway"), Opt(t, "transaction_date"),
                    Opt(t, "account_number") ?? accountNumber, Opt(t, "sub_account"), Opt(t, "code"), Opt(t, "transaction_content") ?? Opt(t, "content"),
                    amountIn > 0 ? "in" : "out", amountIn > 0 ? amountIn : amountOut, Number(t, "accumulated"), Opt(t, "reference_number") ?? Opt(t, "reference_code"),
                    Opt(t, "description"), t.GetRawText()));
            }
            if (data.GetArrayLength() < 100) break;
        }
        return result;
    }

    private async Task<JsonDocument> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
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
            try { return await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken); }
            catch (JsonException) { throw new SepayUnavailableException("Unexpected SePay answer."); }
        }
    }

    private static string? Opt(JsonElement e, string name) => Text(e, name) is { Length: > 0 } v ? v : null;

    private static decimal? Number(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v)) return null;
        if (v.ValueKind == JsonValueKind.Number) return v.TryGetDecimal(out var n) ? n : null;
        return v.ValueKind == JsonValueKind.String && decimal.TryParse(v.GetString(), System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture, out var s) ? s : null;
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

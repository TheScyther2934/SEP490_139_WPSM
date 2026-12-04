using System.Text;
using Application.UseCases.ContractDrafts;
using Application.UseCases.Payments;

namespace API.Endpoints;

// SePay webhook: anonymous (SePay calls it), trusted only by its HMAC-SHA256 signature (or API key) checked in ReceiveSepayWebhook.
// SePay counts a delivery as done only on HTTP 200/201 with {"success": true} within 30 s; otherwise it retries (8 attempts, ~33 minutes).
// The transaction is saved before answering; matching runs right after and never turns a stored transaction into a failed delivery.
public static class SepayWebhookEndpoints
{
    public const string Path = "/webhooks/sepay";

    public static RouteGroupBuilder MapSepayWebhookEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost(Path, async (HttpContext context, ReceiveSepayWebhook receive, MatchBankTransaction match, ILogger<ReceiveSepayWebhook> logger, CancellationToken ct) =>
        {
            string raw;
            using (var reader = new StreamReader(context.Request.Body, Encoding.UTF8))
                raw = await reader.ReadToEndAsync(ct);
            if (raw.Length > 64 * 1024) return Results.Json(new { success = false, message = "Payload too large" }, statusCode: 413);

            var correlationId = context.TraceIdentifier;
            var result = await receive.HandleAsync(new WebhookCall(raw, context.Request.Headers["X-SePay-Signature"], context.Request.Headers["X-SePay-Timestamp"],
                context.Request.Headers.Authorization, context.Connection.RemoteIpAddress?.ToString(),
                context.Request.Headers.Keys.Order().ToList(), context.Request.Headers["X-API-Key"].FirstOrDefault() ?? context.Request.Headers["Apikey"].FirstOrDefault()), correlationId, ct);
            if (!result.Accepted) return Results.Json(new { success = false, message = result.Reason }, statusCode: result.StatusCode);

            if (result.TransactionId is { } id)
            {
                int? paidDraft = null;
                try { paidDraft = await match.HandleAsync(id, correlationId, ct); }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // Stored as Pending: the hourly reconciliation (or a person) matches it later. SePay must not resend it.
                    logger.LogError(ex, "Bank transaction {Id} saved but not matched.", id);
                }
                if (paidDraft is { } draftId) await CreateEventAsync(context.RequestServices, draftId, logger, ct);
            }
            return Results.Json(new { success = true });
        }).AllowAnonymous().DisableAntiforgery();
        return api;
    }

    /// <summary>
    /// Transfer from home: the deposit is paid and the signed contract was stored at issue, so the event is created now. Own scope (and
    /// DbContext), so a failure (slot taken meanwhile…) leaves the matched payment untouched; the failure is logged in another scope and the
    /// accountant creates the event by hand. SePay still gets success: its transaction is stored.
    /// </summary>
    private static async Task CreateEventAsync(IServiceProvider services, int draftId, ILogger logger, CancellationToken ct)
    {
        var scopes = services.GetRequiredService<IServiceScopeFactory>();
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ConvertPaidDeposit>().HandleAsync(draftId, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Deposit of contract draft {DraftId} paid but the event was not created.", draftId);
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<RecordAutoConvertFailure>().HandleAsync(draftId,
                    ex is Domain.Rules.BusinessRuleException ? ex.Message : "lỗi hệ thống khi tạo sự kiện", ct);
            }
            catch (Exception logEx) when (logEx is not OperationCanceledException) { logger.LogError(logEx, "Auto-convert failure of draft {DraftId} not logged.", draftId); }
        }
    }
}

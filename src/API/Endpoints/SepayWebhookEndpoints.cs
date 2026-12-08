using System.Text;
using Application.UseCases.Payments;
using Infrastructure.Payments;

namespace API.Endpoints;

// SePay webhook: anonymous (SePay calls it), trusted only by its HMAC-SHA256 signature (or API key) checked in ReceiveSepayWebhook.
// SePay counts a delivery as done only on HTTP 200/201 with {"success": true} within 30 s; otherwise it retries (8 attempts, ~33 minutes).
// The transaction is saved before answering; matching (and the event / settlement it pays) runs right after in BankTransactionProcessor and
// never turns a stored transaction into a failed delivery. A transaction left Pending is matched by the hourly reconciliation.
public static class SepayWebhookEndpoints
{
    public const string Path = "/webhooks/sepay";

    public static RouteGroupBuilder MapSepayWebhookEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost(Path, async (HttpContext context, ReceiveSepayWebhook receive, BankTransactionProcessor processor, CancellationToken ct) =>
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

            if (result.TransactionId is { } id) await processor.ProcessAsync(id, correlationId, ct);
            return Results.Json(new { success = true });
        }).AllowAnonymous().DisableAntiforgery();
        return api;
    }
}

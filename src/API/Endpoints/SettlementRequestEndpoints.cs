using System.Security.Claims;
using Application.Persistence;
using Application.UseCases.Settlement;
using static API.Endpoints.EndpointHelpers;

namespace API.Endpoints;

// Settlement requests (phiếu tất toán MSKTT, payment flow step 7). Office (Accountant, Admin) reads; only the Accountant approves, returns
// or records cash. The Manager reports the event operated (ManagerPaymentEndpoints); the customer reads the sent request (/customer/settlement-request).
public static class SettlementRequestEndpoints
{
    public static RouteGroupBuilder MapSettlementRequestEndpoints(this RouteGroupBuilder api)
    {
        var office = api.MapGroup("/admin/settlements").RequireAuthorization(p => p.RequireRole(AdminRole, AccountantRole));
        var accountant = api.MapGroup("/admin/settlements").RequireAuthorization(p => p.RequireRole(AccountantRole));

        office.MapGet("", async (string? status, string? search, ISettlementRequestReads reads, CancellationToken ct) =>
            Results.Ok(await reads.ListAsync(status, search, ct)));

        office.MapGet("/{requestId:int}", async (int requestId, ISettlementRequestReads reads, CancellationToken ct) =>
            await reads.GetAsync(requestId, ct) is { } detail ? Results.Ok(detail) : Results.NotFound(new { message = "Không tìm thấy phiếu tất toán." }));

        accountant.MapPost("/{requestId:int}/approve", async (int requestId, ApproveSettlementRequest useCase, ISettlementRequestReads reads, ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var code = await useCase.HandleAsync(requestId, UserId(user), ct);
            return code is null ? Results.NotFound(new { message = "Không tìm thấy phiếu tất toán." })
                : Results.Ok(new { message = $"Đã duyệt và gửi phiếu tất toán {code} cho khách.", detail = await reads.GetAsync(requestId, ct) });
        });

        accountant.MapPost("/{requestId:int}/return", async (int requestId, ReturnSettlementBody body, ReturnSettlementRequest useCase, ISettlementRequestReads reads,
            ClaimsPrincipal user, CancellationToken ct) =>
            await useCase.HandleAsync(requestId, body.Reason, UserId(user), ct)
                ? Results.Ok(new { message = "Đã trả lại phiếu cho quản lý.", detail = await reads.GetAsync(requestId, ct) })
                : Results.NotFound(new { message = "Không tìm thấy phiếu tất toán." }));

        // Multipart: amount, note, receipt (optional photo of the cash receipt).
        accountant.MapPost("/{requestId:int}/cash", async (int requestId, HttpRequest request, CollectSettlementCash useCase, ISettlementRequestReads reads,
            ClaimsPrincipal user, CancellationToken ct) =>
        {
            if (!request.HasFormContentType) return Results.BadRequest(new { message = "Yêu cầu phải ở định dạng multipart/form-data." });
            var form = await request.ReadFormAsync(ct);
            if (!decimal.TryParse(form["amount"].ToString(), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var amount))
                return Results.BadRequest(new { message = "Số tiền không hợp lệ." });
            UploadedFile? receipt = null;
            if (form.Files.GetFile("receipt") is { Length: > 0 } file)
            {
                using var ms = new MemoryStream();
                await file.CopyToAsync(ms, ct);
                receipt = new UploadedFile(file.FileName, ms.ToArray());
            }
            return await useCase.HandleAsync(requestId, new CollectSettlementCashCommand(amount, form["note"].ToString(), receipt), UserId(user), ct)
                ? Results.Ok(new { message = "Đã ghi nhận tiền mặt. Sự kiện đã tất toán.", detail = await reads.GetAsync(requestId, ct) })
                : Results.NotFound(new { message = "Không tìm thấy phiếu tất toán." });
        }).DisableAntiforgery();

        // The customer's sent settlement request (QR, account, code), or null.
        api.MapGet("/customer/settlement-request", async (ISettlementRequestReads reads, ClaimsPrincipal user, CancellationToken ct) =>
            Results.Ok(await reads.GetLatestForCustomerAsync(UserId(user), ct)))
            .RequireAuthorization(p => p.RequireRole(CustomerRole));
        return api;
    }
}

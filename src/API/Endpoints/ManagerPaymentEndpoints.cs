using System;
using System.IO;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Application.Persistence;
using Application.UseCases.Settlement;
using Domain.Services;
using static API.Endpoints.EndpointHelpers;

namespace API.Endpoints;

public static class ManagerPaymentEndpoints
{
    public static RouteGroupBuilder MapManagerPaymentEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/projects/{id}")
            .RequireAuthorization(p => p.RequireRole("Manager", "Admin", "Accountant"));

        // GET /api/wpsm/projects/{id}/payments
        group.MapGet("/payments", async (
            string id,
            IManagerPaymentRepository repo,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var overview = await repo.GetProjectPaymentsAsync(id, UserId(user), Role(user), ct);
            return overview is null
                ? Results.NotFound(new { message = "Không tìm thấy thông tin thanh toán cho sự kiện này." })
                : Results.Ok(overview);
        });

        // POST /api/wpsm/projects/{id}/settlement/report-done  { note }
        // The Manager in charge reports the event operated: the settlement request (MSKTT) is drafted for the Accountant. The Manager no longer
        // records money (cash is recorded by the Accountant, transfers by SePay).
        group.MapPost("/settlement/report-done", async (string id, ReportDoneRequest? request, ReportOperationsDone useCase, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var code = await useCase.HandleAsync(id, UserId(user), request?.Note, ct);
            return code is null ? Results.NotFound(new { message = "Không tìm thấy sự kiện." })
                : Results.Ok(new { code, message = $"Đã báo điều hành xong. Phiếu tất toán {code} chờ kế toán duyệt." });
        }).RequireAuthorization(p => p.RequireRole("Manager"));

        // GET /api/wpsm/projects/{id}/settlement/request: the latest settlement request of the event (Manager in charge or co-operator, office).
        group.MapGet("/settlement/request", async (string id, ISettlementRequestReads reads, ClaimsPrincipal user, CancellationToken ct) =>
            Results.Ok(await reads.GetLatestForEventAsync(id, UserId(user), Role(user), ct)));

        // GET /api/wpsm/projects/{id}/settlement
        group.MapGet("/settlement", async (
            string id,
            IManagerPaymentRepository repo,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var calc = await repo.GetSettlementCalculationAsync(id, UserId(user), Role(user), ct);
            return calc is null
                ? Results.NotFound(new { message = "Không tìm thấy thông tin đối soát tất toán." })
                : Results.Ok(calc);
        });

        // POST /api/wpsm/projects/{id}/settlement/receipt
        // Accountant: nothing left to pay (no settlement request needed): generates the receipt, marks the event settled.
        group.MapPost("/settlement/receipt", async (
            string id,
            IssueSettlementReceipt useCase,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            // Rule violations (event not held, money still due) answer 400 through the error middleware.
            var receipt = await useCase.HandleAsync(id, UserId(user), Role(user), ct);
            return receipt is null
                ? Results.NotFound(new { message = "Không tìm thấy sự kiện." })
                : Results.Ok(receipt);
        }).RequireAuthorization(p => p.RequireRole("Accountant"));

        // GET /api/wpsm/projects/{id}/settlement/receipt
        // Downloads or previews the final settlement receipt PDF
        group.MapGet("/settlement/receipt", async (
            string id,
            IManagerPaymentRepository repo,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var file = await repo.GetSettlementReceiptFileAsync(id, UserId(user), Role(user), ct);
            return file is null
                ? Results.NotFound(new { message = "Biên nhận tất toán chưa được phát hành hoặc không tồn tại." })
                : Results.File(file.Content, file.ContentType, file.FileName);
        });

        // GET /api/wpsm/projects/{id}/payments/{paymentType}/receipt
        group.MapGet("/payments/{paymentType}/receipt", async (
            string id,
            string paymentType,
            IManagerPaymentRepository repo,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var file = await repo.GetPaymentReceiptFileAsync(id, paymentType, UserId(user), Role(user), ct);
            return file is null
                ? Results.NotFound(new { message = $"Không tìm thấy chứng từ cho đợt {paymentType}." })
                : Results.File(file.Content, file.ContentType, file.FileName);
        });

        return api;
    }
}

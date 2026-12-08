using System.Globalization;
using System.Security.Claims;
using Application.Persistence;
using Application.UseCases.ContractDrafts;
using Application.UseCases.Payments;
using static API.Endpoints.EndpointHelpers;

namespace API.Endpoints;

// Payment issues ("Vấn đề thanh toán", payment flow step 4). Office (Accountant, Admin) reads; only the Accountant opens, takes, adds files,
// closes, assigns a transfer to a request or records a refund. Every step is written to the payment log.
public static class PaymentIssueEndpoints
{
    private const string NotFound = "Không tìm thấy vấn đề thanh toán.";

    public static RouteGroupBuilder MapPaymentIssueEndpoints(this RouteGroupBuilder api)
    {
        var office = api.MapGroup("/admin/payment-issues").RequireAuthorization(p => p.RequireRole(AdminRole, AccountantRole));
        var accountant = api.MapGroup("/admin/payment-issues").RequireAuthorization(p => p.RequireRole(AccountantRole));

        office.MapGet("", async (string? status, string? severity, string? search, IPaymentIssueReads reads, CancellationToken ct) =>
            Results.Ok(await reads.ListAsync(status, severity, search, ct)));

        office.MapGet("/count", async (IPaymentIssueReads reads, CancellationToken ct) =>
        {
            var (open, critical) = await reads.CountOpenAsync(ct);
            return Results.Ok(new { open, critical });
        });

        office.MapGet("/{issueId:int}", async (int issueId, IPaymentIssueReads reads, CancellationToken ct) =>
            await reads.GetAsync(issueId, ct) is { } detail ? Results.Ok(detail) : Results.NotFound(new { message = NotFound }));

        // Multipart: kind, severity, title, detail, paymentCode, amount, evidence (optional file).
        accountant.MapPost("", async (HttpRequest request, OpenPaymentIssue useCase, ClaimsPrincipal user, CancellationToken ct) =>
        {
            if (!request.HasFormContentType) return Results.BadRequest(new { message = "Yêu cầu phải ở định dạng multipart/form-data." });
            var form = await request.ReadFormAsync(ct);
            decimal? amount = null;
            if (form["amount"].ToString() is { Length: > 0 } raw)
            {
                if (!decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var value)) return Results.BadRequest(new { message = "Số tiền không hợp lệ." });
                amount = value;
            }
            var id = await useCase.HandleAsync(new OpenPaymentIssueCommand(form["kind"], form["severity"], form["title"], form["detail"], form["paymentCode"], amount,
                await FileOf(form, "evidence", ct)), UserId(user), ct);
            return Results.Ok(new { message = $"Đã mở vấn đề #{id}.", id });
        }).DisableAntiforgery();

        accountant.MapPost("/{issueId:int}/take", async (int issueId, TakePaymentIssue useCase, IPaymentIssueReads reads, ClaimsPrincipal user, CancellationToken ct) =>
            await useCase.HandleAsync(issueId, UserId(user), ct)
                ? Results.Ok(new { message = "Bạn đang xử lý vấn đề này.", detail = await reads.GetAsync(issueId, ct) })
                : Results.NotFound(new { message = NotFound }));

        // Multipart: file, note.
        accountant.MapPost("/{issueId:int}/evidence", async (int issueId, HttpRequest request, AddPaymentIssueEvidence useCase, IPaymentIssueReads reads,
            ClaimsPrincipal user, CancellationToken ct) =>
        {
            if (!request.HasFormContentType) return Results.BadRequest(new { message = "Yêu cầu phải ở định dạng multipart/form-data." });
            var form = await request.ReadFormAsync(ct);
            if (await FileOf(form, "file", ct) is not { } file) return Results.BadRequest(new { message = "Chọn tệp chứng từ." });
            return await useCase.HandleAsync(issueId, file, form["note"], UserId(user), ct)
                ? Results.Ok(new { message = "Đã thêm chứng từ.", detail = await reads.GetAsync(issueId, ct) })
                : Results.NotFound(new { message = NotFound });
        }).DisableAntiforgery();

        accountant.MapPost("/{issueId:int}/resolve", async (int issueId, ResolveIssueBody body, ResolvePaymentIssue useCase, IPaymentIssueReads reads,
            ClaimsPrincipal user, CancellationToken ct) =>
            await useCase.HandleAsync(issueId, body.Resolution, UserId(user), ct)
                ? Results.Ok(new { message = "Đã đóng vấn đề.", detail = await reads.GetAsync(issueId, ct) })
                : Results.NotFound(new { message = NotFound }));

        // The transfer (plus merged ones) pays the request; then the event is created or the settlement completed, as for an automatic match.
        accountant.MapPost("/{issueId:int}/assign", async (int issueId, AssignTransferBody body, AssignTransferToRequest useCase, IPaymentIssueReads reads,
            IServiceScopeFactory scopes, ClaimsPrincipal user, ILogger<AssignTransferToRequest> logger, CancellationToken ct) =>
        {
            var paid = await useCase.HandleAsync(issueId, new AssignTransferCommand(body.PaymentCode, body.MergeIssueIds, body.Note), UserId(user), ct);
            if (paid is null) return Results.NotFound(new { message = NotFound });
            var message = "Đã gán tiền vào phiếu.";
            if (paid.PaidDraftId is { } draftId)
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<ConvertPaidDeposit>().HandleAsync(draftId, ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning(ex, "Deposit of draft {DraftId} assigned but the event was not created.", draftId);
                    message += ex is Domain.Rules.BusinessRuleException ? $" Chưa tạo được sự kiện: {ex.Message}" : " Chưa tạo được sự kiện, hãy tạo tay từ hợp đồng.";
                }
            }
            if (paid.PaidSettlementRequestId is { } requestId)
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<Application.UseCases.Settlement.CompletePaidSettlement>().HandleAsync(requestId, ct);
                    message += " Sự kiện đã tất toán.";
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Settlement request {RequestId} assigned but the event was not settled.", requestId);
                    message += " Chưa hoàn tất tất toán sự kiện, xem nhật ký thanh toán.";
                }
            }
            return Results.Ok(new { message, detail = await reads.GetAsync(issueId, ct) });
        });

        // Multipart: amount, note, proof (required).
        accountant.MapPost("/{issueId:int}/refund", async (int issueId, HttpRequest request, RecordPaymentRefund useCase, IPaymentIssueReads reads,
            ClaimsPrincipal user, CancellationToken ct) =>
        {
            if (!request.HasFormContentType) return Results.BadRequest(new { message = "Yêu cầu phải ở định dạng multipart/form-data." });
            var form = await request.ReadFormAsync(ct);
            if (!decimal.TryParse(form["amount"].ToString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var amount))
                return Results.BadRequest(new { message = "Số tiền không hợp lệ." });
            return await useCase.HandleAsync(issueId, new RefundCommand(amount, form["note"], await FileOf(form, "proof", ct)), UserId(user), ct)
                ? Results.Ok(new { message = "Đã ghi nhận hoàn tiền và đóng vấn đề.", detail = await reads.GetAsync(issueId, ct) })
                : Results.NotFound(new { message = NotFound });
        }).DisableAntiforgery();
        // SePay reconciliation (payment flow step 3): the hourly job runs it; the Accountant can run it now ("Đối soát ngay").
        office.MapGet("/reconcile", async (IReconcileStore reads, CancellationToken ct) => Results.Ok(new { lastRun = await reads.GetLastRunAsync(ct) }));
        accountant.MapPost("/reconcile", async (HttpContext context, ReconcileSepay reconcile, Infrastructure.Payments.BankTransactionProcessor processor, CancellationToken ct) =>
        {
            var report = await reconcile.HandleAsync(byPerson: true, context.TraceIdentifier, ct);
            var paid = 0;
            foreach (var id in report.ToMatch)
                if (await processor.ProcessAsync(id, context.TraceIdentifier, ct) is { PaidDraftId: not null } or { PaidSettlementRequestId: not null }) paid++;
            var message = report.Error is not null
                ? $"{report.Error} Đã khớp lại {report.ToMatch.Count} giao dịch đang chờ."
                : $"Đã đối soát 48 giờ qua: {report.Fetched} giao dịch, {report.Added} giao dịch webhook bỏ sót, {paid} phiếu được ghi đã thu.";
            return Results.Ok(new { message, report.Fetched, report.Added, matched = report.ToMatch.Count, paid, report.Error });
        });

        return api;
    }

    private static async Task<UploadedFile?> FileOf(IFormCollection form, string name, CancellationToken ct)
    {
        if (form.Files.GetFile(name) is not { Length: > 0 } file) return null;
        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, ct);
        return new UploadedFile(file.FileName, ms.ToArray());
    }
}

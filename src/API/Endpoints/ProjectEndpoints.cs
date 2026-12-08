using System.Security.Claims;
using Application.Persistence;
using Application.UseCases.PostEvent;
using Application.UseCases.CoordinationSheets;
using Application.UseCases.EventBooking;
using Application.UseCases.EventStages;
using Infrastructure.Email;
using static API.Endpoints.EndpointHelpers;

namespace API.Endpoints;

// Events: list, create (stage 1), stage 2 service adjustments, deposit receipt, halls, coordination sheet.
public static class ProjectEndpoints
{
    public static RouteGroupBuilder MapProjectEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/bootstrap", async (string? projectCode, IWpsmPortalSnapshotReader repo, ClaimsPrincipal user, CancellationToken ct) =>
            Results.Ok(await repo.GetSnapshotAsync(UserId(user), projectCode, ct))).RequireAuthorization();

        api.MapGet("/projects", async (IProjectRepository repo, ClaimsPrincipal user, CancellationToken ct) =>
            Results.Ok(await repo.GetProjectsAsync(UserId(user), user.FindFirstValue(ClaimTypes.Role), ct)))
            .RequireAuthorization(policy => policy.RequireRole("Manager", "Admin", "Accountant"));

        api.MapGet("/projects/{id}", async (string id, IProjectRepository repo, CancellationToken ct) =>
            await repo.GetProjectAsync(id, ct) is { } project ? Results.Ok(project) : Results.NotFound())
            .RequireAuthorization(policy => policy.RequireRole("Manager", "Admin", "Accountant"));

        // Signing a new event is the accountant's job now (contract drafts, deposit first): POST /admin/contract-drafts.

        api.MapPost("/projects/{id}/resend-credentials", async (string id, ResendCustomerCredentials resend, EmailOptions email, IWebHostEnvironment environment, ClaimsPrincipal user, CancellationToken ct) =>
            await resend.HandleAsync(id, UserId(user), ct) is { } temporaryPassword
                ? Results.Ok(new { temporaryPassword = ShowsPasswordOnScreen(environment, email) ? temporaryPassword : null, emailQueued = true })
                : Results.NotFound())
            .RequireAuthorization(policy => policy.RequireRole("Manager"));

        // Stage 2: the operator proposes the new service lines; they apply only when the customer confirms (ServiceAdjustmentUseCases).
        api.MapPut("/projects/{id}/specification", async (string id, SpecificationRequest request, ProposeServiceAdjustment useCase, ClaimsPrincipal user, CancellationToken ct) =>
            await useCase.HandleAsync(id, UserId(user), new SpecificationCommand(request.Summary, request.GuestCount, request.Items, request.Note, request.NoteType), ct) is { } project
                ? Results.Ok(project) : Results.NotFound())
            .RequireAuthorization(policy => policy.RequireRole("Manager"));

        api.MapGet("/projects/{id}/adjustments", async (string id, IServiceAdjustmentReads reads, ClaimsPrincipal user, CancellationToken ct) =>
            await reads.ListForEventAsync(id, UserId(user), user.FindFirstValue(ClaimTypes.Role) ?? "", ct) is { } list ? Results.Ok(list) : Results.NotFound())
            .RequireAuthorization(policy => policy.RequireRole("Manager", "Admin", "Accountant"));

        api.MapPost("/projects/{id}/adjustments/withdraw", async (string id, WithdrawServiceAdjustment useCase, ClaimsPrincipal user, CancellationToken ct) =>
            await useCase.HandleAsync(id, UserId(user), ct) ? Results.Ok(new { message = "Đã rút lại đề xuất. Khách được thông báo." }) : Results.NotFound())
            .RequireAuthorization(policy => policy.RequireRole("Manager"));

        api.MapPost("/projects/{id}/deposit-receipt", async (string id, IFormFile receipt, RecordDepositReceipt record, IFileService files, ClaimsPrincipal user, CancellationToken ct) =>
        {
            if (receipt.Length is <= 0 or > 10 * 1024 * 1024)
                return Results.BadRequest(new { message = "Chứng từ không được trống và tối đa 10 MB." });
            // Stored like every file (type checked by content, phone photos converted); the payment keeps the storage key.
            await using var content = receipt.OpenReadStream();
            var stored = await files.UploadAsync(new FileUploadCommand(content, receipt.FileName, "DepositReceipt", id, UserId(user)), ct);
            if (stored is null || !await record.HandleAsync(id, UserId(user), stored, ct)) return Results.NotFound();
            return Results.Ok(new { message = "Đã lưu biên nhận tiền đặt cọc.", paymentStatus = "Paid" });
        }).RequireAuthorization(policy => policy.RequireRole("Manager")).DisableAntiforgery();

        // Halls with free slots for a date: the accountant drafts contracts on them (payment flow step 2); the Manager reads them too.
        api.MapGet("/halls", async (DateOnly? date, IProjectRepository repo, CancellationToken ct) => Results.Ok(await repo.GetHallsAsync(date, ct)))
            .RequireAuthorization(policy => policy.RequireRole("Manager", "Admin", "Accountant"));

        api.MapGet("/projects/{id}/deposit-receipt", async (string id, IProjectRepository repo, IFileService files, ClaimsPrincipal user, CancellationToken ct) =>
        {
            // Only the event's operators (and Admin) may read it.
            if (!await repo.CanAccessAsync(id, UserId(user), user.FindFirstValue(ClaimTypes.Role) ?? "", ct)) return Results.NotFound();
            if (await repo.GetDepositReceiptAsync(id, ct) is { } receipt && await files.ReadAsync(receipt.StorageKey, ct) is { } content)
                return Results.File(content, receipt.ContentType, receipt.FileName);
            return Results.NotFound(new { message = "Không tìm thấy biên nhận tiền đặt cọc." });
        }).RequireAuthorization(policy => policy.RequireRole("Manager", "Admin", "Accountant"));

        // Coordination sheet (BEO) and department sheets: frozen once the event is locked, re-approved after a confirmed addon.
        api.MapGet("/projects/{id}/beo", async (string id, IBeoRepository repo, ClaimsPrincipal user, CancellationToken ct) =>
            await repo.GetBeoAsync(id, UserId(user), ct) is { } beo ? Results.Ok(beo) : Results.NotFound())
            .RequireAuthorization(policy => policy.RequireRole("Manager", "Admin", "Accountant"));

        api.MapPut("/projects/{id}/beo/draft", async (string id, SaveBeoRequest request, SaveCoordinationSheetDraft useCase, ClaimsPrincipal user, CancellationToken ct) =>
            await useCase.HandleAsync(id, UserId(user), request.Notes, ct) is { } beo ? Results.Ok(beo) : Results.NotFound())
            .RequireAuthorization(policy => policy.RequireRole("Manager"));

        api.MapPost("/projects/{id}/beo/freeze", async (string id, SaveBeoRequest? request, FreezeCoordinationSheet freeze, ClaimsPrincipal user, CancellationToken ct) =>
            await freeze.HandleAsync(id, UserId(user), request?.Notes, ct) is { } beo ? Results.Ok(beo) : Results.NotFound())
            .RequireAuthorization(policy => policy.RequireRole("Manager"));

        api.MapPost("/projects/{id}/beo/department-sheets", async (string id, GenerateDepartmentSheets useCase, ClaimsPrincipal user, CancellationToken ct) =>
            await useCase.HandleAsync(id, UserId(user), ct) is { } beo ? Results.Ok(beo) : Results.NotFound())
            .RequireAuthorization(policy => policy.RequireRole("Manager"));

        api.MapGet("/projects/{id}/beo/department-sheets/{department}/pdf", async (string id, string department, IBeoRepository repo, ClaimsPrincipal user, CancellationToken ct) =>
            await repo.ExportDepartmentSheetAsync(id, department, UserId(user), ct) is { } pdf
                ? Results.File(pdf.Content, pdf.ContentType, pdf.FileName)
                : Results.NotFound())
            .RequireAuthorization(policy => policy.RequireRole("Manager", "Admin", "Accountant"));

        api.MapPost("/projects/beo/compile-t7", async (CompileLockedDrafts useCase, CancellationToken ct) =>
            Results.Ok(new { compiled = await useCase.HandleAsync(ct) }))
            .RequireAuthorization(policy => policy.RequireRole("Manager", "Admin", "Accountant"));

        // M-18, M-19, M-20: Manager Complaints List, Detail & Respond / Escalate (UC-35, UC-36, BF-08)
        api.MapGet("/manager/complaints", async (string? projectCode, IComplaintRatingRepository repo, ClaimsPrincipal user, CancellationToken ct) =>
            Results.Ok(await repo.GetManagerComplaintsAsync(UserId(user), projectCode, ct)))
            .RequireAuthorization(policy => policy.RequireRole("Manager"));

        api.MapGet("/manager/complaints/{complaintCode}", async (string complaintCode, IComplaintRatingRepository repo, ClaimsPrincipal user, CancellationToken ct) =>
            await repo.GetManagerComplaintAsync(UserId(user), complaintCode, ct) is { } item ? Results.Ok(item) : Results.NotFound())
            .RequireAuthorization(policy => policy.RequireRole("Manager"));

        api.MapPost("/manager/complaints/{complaintCode}/action", async (string complaintCode, ManagerComplaintActionRequest request, RespondToComplaint useCase, ClaimsPrincipal user, CancellationToken ct) =>
            await useCase.HandleAsync(UserId(user), complaintCode, request.Action, request.Note, ct) is { } item ? Results.Ok(item) : Results.NotFound())
            .RequireAuthorization(policy => policy.RequireRole("Manager"));

        return api;
    }
}

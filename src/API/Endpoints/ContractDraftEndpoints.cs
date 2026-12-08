using System.Security.Claims;
using Application.Persistence;
using Application.UseCases.ContractDrafts;
using Domain.Rules;
using Infrastructure.Email;
using Microsoft.AspNetCore.Mvc;
using static API.Endpoints.EndpointHelpers;

namespace API.Endpoints;

public sealed record ContractDraftRequest(CreateProjectRequest Contract, int ManagerId, string? Note);
public sealed record CancelDraftRequest(string? Reason);

// Accountant contracts (step 2 of the payment flow): draft, deposit request with its way to pay, change of that way, deposit confirmed -> event created.
// The Accountant acts; the Admin only reads. The Manager no longer signs events, they operate the ones handed to them.
public static class ContractDraftEndpoints
{
    private const long MaxFileBytes = 10 * 1024 * 1024;

    public static RouteGroupBuilder MapContractDraftEndpoints(this RouteGroupBuilder api)
    {
        var office = api.MapGroup("/admin").RequireAuthorization(policy => policy.RequireRole(Office));
        var accountant = api.MapGroup("/admin").RequireAuthorization(policy => policy.RequireRole(AccountantRole));

        office.MapGet("/contract-drafts", async (string? search, string? status, int? page, int? pageSize, IContractDraftRepository repo, CancellationToken ct) =>
            Results.Ok(await repo.SearchAsync(new ContractDraftQuery(search, status, page ?? 1, pageSize ?? 20), ct)));
        accountant.MapGet("/contract-drafts/managers", async (IContractDraftRepository repo, CancellationToken ct) => Results.Ok(await repo.GetActiveManagersAsync(ct)));
        office.MapGet("/contract-drafts/{id:int}", async (int id, IContractDraftRepository repo, CancellationToken ct) =>
            await repo.GetAsync(id, ct) is { } detail ? Results.Ok(detail) : Results.NotFound(new { message = "Không tìm thấy hợp đồng." }));

        accountant.MapPost("/contract-drafts", async (ContractDraftRequest request, SaveContractDraft useCase, IContractDraftRepository repo, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var id = await useCase.HandleAsync(null, Command(request), UserId(user), ct);
            return Results.Created($"/api/wpsm/admin/contract-drafts/{id}", await repo.GetAsync(id, ct));
        });
        accountant.MapPut("/contract-drafts/{id:int}", (int id, ContractDraftRequest request, SaveContractDraft useCase, IContractDraftRepository repo, ClaimsPrincipal user,
            CancellationToken ct) => Found(async () => { await useCase.HandleAsync(id, Command(request), UserId(user), ct); return await repo.GetAsync(id, ct); }));
        // Multipart: option (Cash | CounterTransfer | LaterTransfer), signedContract (required for LaterTransfer), note. A call without a
        // form (older scripts) issues a counter transfer.
        accountant.MapPost("/contract-drafts/{id:int}/issue", async (int id, HttpRequest http, IssueDepositRequest useCase, IContractDraftRepository repo, EmailOptions email,
            IWebHostEnvironment environment, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var form = http.HasFormContentType ? await http.ReadFormAsync(ct) : null;
            var signed = form?.Files.GetFile("signedContract");
            if (signed is { Length: > MaxFileBytes }) return Results.BadRequest(new { message = "Mỗi tệp tối đa 10 MB." });
            try
            {
                var (code, temporaryPassword) = await useCase.HandleAsync(id,
                    new IssueDepositCommand(form is null ? DepositOptions.CounterTransfer : form["option"].ToString(), await Read(signed, ct), form?["note"].ToString()), UserId(user), ct);
                return Results.Ok(new
                {
                    code,
                    temporaryPassword = ShowsPasswordOnScreen(environment, email) ? temporaryPassword : null,
                    newCustomerAccount = temporaryPassword is not null,
                    draft = await repo.GetAsync(id, ct)
                });
            }
            catch (KeyNotFoundException) { return Results.NotFound(new { message = "Không tìm thấy hợp đồng." }); }
        }).DisableAntiforgery();
        // Multipart: option, reason (required), signedContract (when moving to LaterTransfer without one).
        accountant.MapPost("/contract-drafts/{id:int}/change-option", async (int id, [FromForm] string? option, [FromForm] string? reason, IFormFile? signedContract,
            ChangeDepositOption useCase, IContractDraftRepository repo, EmailOptions email, IWebHostEnvironment environment, ClaimsPrincipal user, CancellationToken ct) =>
        {
            if (signedContract is { Length: > MaxFileBytes }) return Results.BadRequest(new { message = "Mỗi tệp tối đa 10 MB." });
            try
            {
                var temporaryPassword = await useCase.HandleAsync(id, new ChangeDepositOptionCommand(option, reason, await Read(signedContract, ct)), UserId(user), ct);
                return Results.Ok(new
                {
                    temporaryPassword = ShowsPasswordOnScreen(environment, email) ? temporaryPassword : null,
                    newCustomerAccount = temporaryPassword is not null,
                    draft = await repo.GetAsync(id, ct)
                });
            }
            catch (KeyNotFoundException) { return Results.NotFound(new { message = "Không tìm thấy hợp đồng." }); }
        }).DisableAntiforgery();
        accountant.MapPost("/contract-drafts/{id:int}/cancel", (int id, CancelDraftRequest request, CancelContractDraft useCase, IContractDraftRepository repo, ClaimsPrincipal user,
            CancellationToken ct) => Found(async () => { await useCase.HandleAsync(id, request.Reason, UserId(user), ct); return await repo.GetAsync(id, ct); }));

        // Multipart: method (Cash | Bank), signedContract (required), transferProof (required for Bank), note.
        accountant.MapPost("/contract-drafts/{id:int}/confirm", async (int id, [FromForm] string? method, [FromForm] string? note, IFormFile? signedContract,
            IFormFile? transferProof, ConfirmDeposit useCase, IContractDraftRepository repo, EmailOptions email, IWebHostEnvironment environment, ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            if (signedContract is { Length: > MaxFileBytes } || transferProof is { Length: > MaxFileBytes })
                return Results.BadRequest(new { message = "Mỗi tệp tối đa 10 MB." });
            try
            {
                var (projectCode, temporaryPassword) = await useCase.HandleAsync(id,
                    new ConfirmDepositCommand(method, await Read(signedContract, ct), await Read(transferProof, ct), note), UserId(user), ct);
                return Results.Ok(new
                {
                    projectCode,
                    temporaryPassword = ShowsPasswordOnScreen(environment, email) ? temporaryPassword : null,
                    newCustomerAccount = temporaryPassword is not null,
                    draft = await repo.GetAsync(id, ct)
                });
            }
            catch (KeyNotFoundException) { return Results.NotFound(new { message = "Không tìm thấy hợp đồng." }); }
        }).DisableAntiforgery();

        // Customer: the contracts made for their account before the event exists (transfer from home): waiting, or cancelled.
        api.MapGet("/customer/contracts", async (IContractDraftRepository repo, ClaimsPrincipal user, CancellationToken ct) =>
            Results.Ok(await repo.GetForCustomerAsync(UserId(user), ct))).RequireAuthorization(policy => policy.RequireRole("Customer"));
        // Manager: contracts handed to them whose deposit is still awaited (read only; the event appears once paid).
        api.MapGet("/manager/pending-contracts", async (IContractDraftRepository repo, ClaimsPrincipal user, CancellationToken ct) =>
            Results.Ok(await repo.GetPendingForManagerAsync(UserId(user), ct))).RequireAuthorization(policy => policy.RequireRole("Manager"));
        return api;
    }

    private static ContractDraftCommand Command(ContractDraftRequest r) => new(
        new CreateProjectCommand(r.Contract.CoupleName, r.Contract.CustomerEmail, r.Contract.CustomerPhone, r.Contract.Hall, r.Contract.Slot, r.Contract.EventDate,
            r.Contract.BaseValue, r.Contract.DepositAmount, "Bank", null, r.Contract.Items, r.Contract.PolicyStamp, r.Contract.PackageId, r.Contract.TableCount),
        r.ManagerId, r.Note);

    private static async Task<IResult> Found(Func<Task<ContractDraftDetail?>> action)
    {
        try { return Results.Ok(await action()); }
        catch (KeyNotFoundException) { return Results.NotFound(new { message = "Không tìm thấy hợp đồng." }); }
    }

    private static async Task<UploadedFile?> Read(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0) return null;
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        return new UploadedFile(file.FileName, buffer.ToArray());
    }
}

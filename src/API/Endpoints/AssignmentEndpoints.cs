using System.Security.Claims;
using Application.Persistence;
using Application.UseCases.Assignments;
using static API.Endpoints.EndpointHelpers;

namespace API.Endpoints;

// Manager in charge of an event (payment flow step 5): the Manager accepts within 24 hours or refuses; the Accountant gives the event to
// someone else while nobody accepted it; afterwards only the Manager in charge hands it over (the receiver accepts too). Co-operators only
// watch: the gate in Program.cs refuses their changes.
public static class AssignmentEndpoints
{
    public static RouteGroupBuilder MapAssignmentEndpoints(this RouteGroupBuilder api)
    {
        var anyone = api.MapGroup("/projects/{id}").RequireAuthorization(p => p.RequireRole("Manager", AdminRole, AccountantRole));
        var manager = api.MapGroup("/projects/{id}").RequireAuthorization(p => p.RequireRole("Manager"));

        anyone.MapGet("/assignment", async (string id, IManagerAssignmentReads reads, ClaimsPrincipal user, CancellationToken ct) =>
            await reads.GetForEventAsync(id, UserId(user), Role(user), ct) is { } view ? Results.Ok(view) : Results.NotFound());

        // Active Managers to choose from (reassign, hand over).
        anyone.MapGet("/assignment/managers", async (IContractDraftRepository repo, CancellationToken ct) => Results.Ok(await repo.GetActiveManagersAsync(ct)));

        manager.MapPost("/assignment/accept", async (string id, AcceptManagerAssignment useCase, IManagerAssignmentReads reads, ClaimsPrincipal user, CancellationToken ct) =>
            await useCase.HandleAsync(id, UserId(user), ct)
                ? Results.Ok(new { message = "Bạn đã nhận phụ trách sự kiện.", assignment = await reads.GetForEventAsync(id, UserId(user), Role(user), ct) })
                : Results.NotFound());

        manager.MapPost("/assignment/refuse", async (string id, ReasonRequest request, RefuseManagerAssignment useCase, ClaimsPrincipal user, CancellationToken ct) =>
            await useCase.HandleAsync(id, UserId(user), request.Reason, ct) ? Results.Ok(new { message = "Đã từ chối. Người giao được thông báo." }) : Results.NotFound());

        api.MapPost("/projects/{id}/assignment/reassign", async (string id, ReassignRequest request, ReassignManager useCase, IManagerAssignmentReads reads,
            ClaimsPrincipal user, CancellationToken ct) =>
            await useCase.HandleAsync(id, request.ManagerId, request.Note, UserId(user), ct)
                ? Results.Ok(new { message = "Đã giao cho quản lý mới. Họ có 24 giờ để nhận.", assignment = await reads.GetForEventAsync(id, UserId(user), Role(user), ct) })
                : Results.NotFound())
            .RequireAuthorization(p => p.RequireRole(AccountantRole));

        manager.MapPost("/handover", async (string id, HandoverRequest request, RequestHandover useCase, IManagerAssignmentReads reads, ClaimsPrincipal user,
            CancellationToken ct) =>
            await useCase.HandleAsync(id, UserId(user), request.ManagerId, request.Reason, ct)
                ? Results.Ok(new { message = "Đã gửi yêu cầu chuyển giao. Bạn vẫn phụ trách đến khi người kia nhận.", assignment = await reads.GetForEventAsync(id, UserId(user), Role(user), ct) })
                : Results.NotFound());

        manager.MapPost("/handover/cancel", async (string id, CancelHandover useCase, IManagerAssignmentReads reads, ClaimsPrincipal user, CancellationToken ct) =>
            await useCase.HandleAsync(id, UserId(user), ct)
                ? Results.Ok(new { message = "Đã rút lại yêu cầu chuyển giao.", assignment = await reads.GetForEventAsync(id, UserId(user), Role(user), ct) })
                : Results.NotFound());

        api.MapGet("/manager/assignments", async (IManagerAssignmentReads reads, ClaimsPrincipal user, CancellationToken ct) =>
            Results.Ok(await reads.ListMinePendingAsync(UserId(user), ct)))
            .RequireAuthorization(p => p.RequireRole("Manager"));

        api.MapGet("/admin/assignments", async (IManagerAssignmentReads reads, CancellationToken ct) => Results.Ok(await reads.ListAwaitingAsync(ct)))
            .RequireAuthorization(p => p.RequireRole(AdminRole, AccountantRole));
        return api;
    }
}

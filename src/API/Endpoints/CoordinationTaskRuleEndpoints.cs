using Application.UseCases.Configuration;
using static API.Endpoints.EndpointHelpers;

namespace API.Endpoints;

public sealed record CoordinationTaskRuleRequest(
    string? Category, int SortOrder, string? TaskName, bool PerItem, string? Department,
    int? DayOffset, string? AtTime, int? MinutesBeforeSlot, bool ProofRequired);

// Admin configures the rules that generate coordination tasks from locked services, per service category
// (replaces the hard-coded CoordinationPlan.Rules dictionary, requested on Discord #sep-code 09/12/2026).
public static class CoordinationTaskRuleEndpoints
{
    public static RouteGroupBuilder MapCoordinationTaskRuleEndpoints(this RouteGroupBuilder api)
    {
        var admin = api.MapGroup("/admin/coordination-task-rules").RequireAuthorization(policy => policy.RequireRole(AdminRole));

        admin.MapGet("", async (ListCoordinationTaskRules useCase, CancellationToken ct) => Results.Ok(await useCase.HandleAsync(ct)));

        admin.MapPost("", async (CoordinationTaskRuleRequest request, AddCoordinationTaskRule useCase, CancellationToken ct) =>
            Results.Ok(await useCase.HandleAsync(ToCommand(request), ct)));

        admin.MapPut("/{ruleId:int}", async (int ruleId, CoordinationTaskRuleRequest request, UpdateCoordinationTaskRule useCase, CancellationToken ct) =>
            await useCase.HandleAsync(ruleId, ToCommand(request), ct) is { } views ? Results.Ok(views) : Results.NotFound());

        admin.MapDelete("/{ruleId:int}", async (int ruleId, DeleteCoordinationTaskRule useCase, CancellationToken ct) =>
            await useCase.HandleAsync(ruleId, ct) ? Results.NoContent() : Results.NotFound());

        return api;
    }

    private static CoordinationTaskRuleCommand ToCommand(CoordinationTaskRuleRequest x) =>
        new(x.Category, x.SortOrder, x.TaskName, x.PerItem, x.Department, x.DayOffset, x.AtTime, x.MinutesBeforeSlot, x.ProofRequired);
}

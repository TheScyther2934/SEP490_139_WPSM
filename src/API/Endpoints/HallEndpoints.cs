using Application.Persistence;
using Application.UseCases.Halls;

namespace API.Endpoints;

public sealed record HallRequest(string Name, int MinCapacity, int MaxCapacity, decimal BasePrice, IReadOnlyList<string>? Slots);
public sealed record HallStatusRequest(bool Active);

// A-20 hall management (outside the SRS): the Admin edits, the Accountant only reads (same pattern as Catalog/Packages/
// PriceFrames, ACC-CATALOG-ACCESS). Managers keep reading active halls through GET /halls (M-03).
public static class HallEndpoints
{
    public static RouteGroupBuilder MapHallEndpoints(this RouteGroupBuilder api)
    {
        var admin = api.MapGroup("/admin/halls").RequireAuthorization(policy => policy.RequireRole("Admin"));
        var adminRead = api.MapGroup("/admin/halls").RequireAuthorization(policy => policy.RequireRole("Admin", "Accountant"));
        adminRead.MapGet("", async (ListHalls useCase, CancellationToken ct) => Results.Ok(await useCase.HandleAsync(ct)));
        admin.MapPost("", async (HallRequest request, AddHall useCase, CancellationToken ct) =>
        {
            var created = await useCase.HandleAsync(ToCommand(request), ct);
            return Results.Created($"/api/wpsm/admin/halls/{created.Id}", created);
        });
        admin.MapPut("/{hallId:int}", async (int hallId, HallRequest request, UpdateHall useCase, CancellationToken ct) =>
            await useCase.HandleAsync(hallId, ToCommand(request), ct) is { } hall ? Results.Ok(hall) : Results.NotFound());
        admin.MapPut("/{hallId:int}/status", async (int hallId, HallStatusRequest request, SetHallStatus useCase, CancellationToken ct) =>
            await useCase.HandleAsync(hallId, request.Active, ct) is { } hall ? Results.Ok(hall) : Results.NotFound());
        return api;
    }

    private static HallCommand ToCommand(HallRequest x) => new(x.Name, x.MinCapacity, x.MaxCapacity, x.BasePrice, x.Slots ?? []);
}

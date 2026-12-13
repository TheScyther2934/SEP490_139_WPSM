using System.Security.Claims;
using Application.Persistence;
using Application.UseCases.Configuration;
using static API.Endpoints.EndpointHelpers;

namespace API.Endpoints;

public sealed record PackageItemRequest(int CatalogItemId, int Quantity, bool PerTable);
public sealed record PackageRequest(string? Name, string? Description, int SuggestedFromGuests, int SortOrder, bool Active, IReadOnlyList<PackageItemRequest>? Items);
public sealed record ServiceCategoryRequest(string? Code, string? Name, int SortOrder, bool Active = true);

// A-21 combos and A-22 service categories (outside the SRS). Read by the screens that need them, changed by the Admin only.
public static class PackageEndpoints
{
    public static RouteGroupBuilder MapPackageEndpoints(this RouteGroupBuilder api)
    {
        // The contract form: active combos with their active services.
        api.MapGet("/packages", async (ListPackages useCase, CancellationToken ct) => Results.Ok(await useCase.HandleAsync(true, ct)))
            .RequireAuthorization(policy => policy.RequireRole("Manager", "Admin", "Accountant"));
        // Every picker of a category (catalog, specification): active categories.
        api.MapGet("/service-categories", async (ListServiceCategories useCase, CancellationToken ct) => Results.Ok(await useCase.HandleAsync(true, ct)))
            .RequireAuthorization();

        // Full list including inactive: the Admin edits it, the Accountant only reads it (catalog/packages/price-frames are read-only for the Accountant).
        var adminRead = api.MapGroup("/admin").RequireAuthorization(policy => policy.RequireRole("Admin", "Accountant"));
        adminRead.MapGet("/packages", async (ListPackages useCase, CancellationToken ct) => Results.Ok(await useCase.HandleAsync(false, ct)));
        adminRead.MapGet("/service-categories", async (ListServiceCategories useCase, CancellationToken ct) => Results.Ok(await useCase.HandleAsync(false, ct)));

        var admin = api.MapGroup("/admin").RequireAuthorization(policy => policy.RequireRole("Admin"));
        admin.MapPost("/packages", async (PackageRequest request, SavePackage useCase, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var created = await useCase.HandleAsync(null, ToCommand(request), UserId(user), ct);
            return Results.Created($"/api/wpsm/admin/packages/{created!.PackageId}", created);
        });
        admin.MapPut("/packages/{packageId:int}", async (int packageId, PackageRequest request, SavePackage useCase, ClaimsPrincipal user, CancellationToken ct) =>
            await useCase.HandleAsync(packageId, ToCommand(request), UserId(user), ct) is { } saved ? Results.Ok(saved) : Results.NotFound());

        admin.MapPost("/service-categories", async (ServiceCategoryRequest request, AddServiceCategory useCase, CancellationToken ct) =>
        {
            var created = await useCase.HandleAsync(new ServiceCategoryCommand(request.Code, request.Name, request.SortOrder, true), ct);
            return Results.Created($"/api/wpsm/admin/service-categories/{Uri.EscapeDataString(created.Code)}", created);
        });
        // The code may contain "/" (Photo/Video): it is sent URL-encoded and read from the catch-all segment.
        admin.MapPut("/service-categories/{**code}", async (string code, ServiceCategoryRequest request, UpdateServiceCategory useCase, CancellationToken ct) =>
            await useCase.HandleAsync(Uri.UnescapeDataString(code), new ServiceCategoryCommand(code, request.Name, request.SortOrder, request.Active), ct) is { } saved
                ? Results.Ok(saved) : Results.NotFound());
        return api;
    }

    private static PackageCommand ToCommand(PackageRequest x) => new(x.Name, x.Description, x.SuggestedFromGuests, x.SortOrder, x.Active,
        (x.Items ?? []).Select(i => new PackageItemCommand(i.CatalogItemId, i.Quantity, i.PerTable)).ToList());
}

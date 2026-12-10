using System.Security.Claims;
using Application.Persistence;
using static API.Endpoints.EndpointHelpers;

namespace API.Endpoints;

// Entry point for every /api/wpsm endpoint; each feature group lives in its own *Endpoints.cs file.
public static class WpsmApiEndpoints
{
    private const string ProjectsPrefix = "/api/wpsm/projects/";

    public static RouteGroupBuilder MapWpsmApi(this WebApplication app)
    {
        var api = app.MapGroup("/api/wpsm");
        api.AddEndpointFilter(async (invocation, next) =>
        {
            var context = invocation.HttpContext;
            var path = context.Request.Path.Value ?? "";
            if (context.User.Identity?.IsAuthenticated == true)
            {
                if (context.User.FindFirstValue("MustChangePassword") == bool.TrueString &&
                    path is not ("/api/wpsm/auth/change-password" or "/api/wpsm/profile"))
                    return Results.Json(new { message = "Vui lòng đổi mật khẩu trước khi sử dụng hệ thống." }, statusCode: 403);
                // GBR-12: the segment right after /projects/ is always the project code. Route parameter names differ
                // ({id} vs {projectCode}, and {id:int} can be a task id), so reading RouteValues["id"] rejected valid owners.
                if (path.StartsWith(ProjectsPrefix, StringComparison.OrdinalIgnoreCase) &&
                    Uri.UnescapeDataString(path[ProjectsPrefix.Length..].Split('/')[0]) is { Length: > 0 } code &&
                    !await context.RequestServices.GetRequiredService<IProjectRepository>().CanAccessAsync(code, UserId(context.User),
                        context.User.FindFirstValue(ClaimTypes.Role) ?? "", context.RequestAborted))
                    return Results.NotFound(new { message = "Không tìm thấy sự kiện trong phạm vi tài khoản." });
            }
            return await next(invocation);
        });

        api.MapProjectEndpoints();
        api.MapProjectManagerEndpoints();
        api.MapFileEndpoints();
        api.MapConfigurationEndpoints();
        api.MapAdminEndpoints();
        api.MapHallEndpoints();
        api.MapPackageEndpoints();
        api.MapCoordinationTaskRuleEndpoints();
        api.MapAuthEndpoints();
        api.MapCustomerEndpoints();
        api.MapEventFlowEndpoints();
        api.MapOperationsEndpoints();
        api.MapCustomerPaymentEndpoints();
        api.MapManagerPaymentEndpoints();
        api.MapPaymentAdminEndpoints();
        api.MapContractDraftEndpoints();
        api.MapSettlementRequestEndpoints();
        api.MapPaymentIssueEndpoints();
        api.MapAssignmentEndpoints();
        api.MapSepayWebhookEndpoints();
        api.MapNotificationEndpoints();
        api.MapOverdueAlertEndpoints();
        api.MapManagerDashboardEndpoints();
        api.MapSupplierEndpoints();
        // OperationsEndpoints (day-of, feedback, resources, catalog) is mapped once above:
        // mapping it twice makes every one of its routes ambiguous at runtime.
        return api;
    }

    // React Router owns every non-API path; unknown /api paths stay 404.
    public static WebApplication MapSpaFallback(this WebApplication app)
    {
        app.MapFallback((HttpContext context, IWebHostEnvironment environment) =>
        {
            if (context.Request.Path.StartsWithSegments("/api")) return Results.NotFound();
            var index = environment.WebRootFileProvider.GetFileInfo("index.html");
            return index.Exists && index.PhysicalPath is { } path ? Results.File(path, "text/html; charset=utf-8") : Results.NotFound();
        });
        return app;
    }
}

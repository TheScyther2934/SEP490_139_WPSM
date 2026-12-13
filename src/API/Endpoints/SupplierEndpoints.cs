using System.Security.Claims;
using Application.Persistence;
using Application.UseCases.Suppliers;
using static API.Endpoints.EndpointHelpers;

namespace API.Endpoints;

public sealed record SupplierRequest(string? Name, string? Phone, string? ServiceType);
public sealed record SupplierStatusRequest(string Status);
public sealed record SupplierPaymentRequest(int SupplierId, int? SpecItemId, string? Description, decimal Amount);

// Danh mục nhà cung cấp (Admin) và chi phí trả nhà cung cấp theo dòng dịch vụ của một sự kiện
// (Manager ghi nhận Due, Kế toán xác nhận Paid; Admin chỉ xem), cùng báo cáo lợi nhuận dự kiến của sự kiện.
// /projects/{id}/... routes pass the GBR-12 filter in WpsmApiEndpoints before reaching here.
public static class SupplierEndpoints
{
    private const long ReceiptLimit = 10 * 1024 * 1024;
    private static IResult OkOrNotFound(object? value) => value is null ? Results.NotFound() : Results.Ok(value);

    public static RouteGroupBuilder MapSupplierEndpoints(this RouteGroupBuilder api)
    {
        // Danh mục nhà cung cấp dùng chung giữa các sự kiện: Admin quản lý; Manager/Kế toán chỉ đọc (để chọn khi ghi chi phí).
        var admin = api.MapGroup("/admin").RequireAuthorization(policy => policy.RequireRole("Admin"));
        var supplierReaders = api.MapGroup("/admin").RequireAuthorization(policy => policy.RequireRole("Manager", "Admin", "Accountant"));
        supplierReaders.MapGet("/suppliers", async (string? status, ISupplierRepository repo, CancellationToken ct) =>
            Results.Ok(await repo.ListAsync(status, ct)));
        admin.MapPost("/suppliers", async (SupplierRequest request, CreateSupplier useCase, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var supplier = await useCase.HandleAsync(new SupplierCommand(request.Name ?? "", request.Phone, request.ServiceType ?? ""), UserId(user), ct);
            return Results.Created($"/api/wpsm/admin/suppliers/{supplier.Id}", supplier);
        });
        admin.MapPut("/suppliers/{supplierId:int}", async (int supplierId, SupplierRequest request, EditSupplier useCase, CancellationToken ct) =>
            OkOrNotFound(await useCase.HandleAsync(supplierId, new SupplierCommand(request.Name ?? "", request.Phone, request.ServiceType ?? ""), ct)));
        admin.MapPost("/suppliers/{supplierId:int}/status", async (int supplierId, SupplierStatusRequest request, SetSupplierStatus useCase, CancellationToken ct) =>
            OkOrNotFound(await useCase.HandleAsync(supplierId, request.Status, ct)));

        // Chi phí trả nhà cung cấp trên mọi sự kiện (màn "Chi phí nhà cung cấp"): Admin chỉ đọc, Kế toán đọc và xác nhận đã chi.
        var office = api.MapGroup("/admin").RequireAuthorization(policy => policy.RequireRole("Admin", "Accountant"));
        office.MapGet("/supplier-payments", async (string? status, string? search, ISupplierPaymentRepository repo, CancellationToken ct) =>
            Results.Ok(await repo.ListAllAsync(status, search, ct)));

        // Chi phí trả nhà cung cấp theo dòng dịch vụ của một sự kiện cụ thể.
        var staff = api.MapGroup("/projects/{id}").RequireAuthorization(policy => policy.RequireRole("Manager", "Admin", "Accountant"));
        var manager = api.MapGroup("/projects/{id}").RequireAuthorization(policy => policy.RequireRole("Manager"));
        // Chỉ Kế toán xác nhận đã chi (Admin chỉ xem, theo yêu cầu người dùng); đọc vẫn ở nhóm `staff` phía trên.
        var finance = api.MapGroup("/projects/{id}").RequireAuthorization(policy => policy.RequireRole("Accountant"));

        staff.MapGet("/supplier-payments", async (string id, ISupplierPaymentRepository repo, CancellationToken ct) =>
            Results.Ok(await repo.ListPaymentsAsync(id, ct)));
        staff.MapGet("/profit", async (string id, ISupplierPaymentRepository repo, CancellationToken ct) =>
            OkOrNotFound(await repo.GetProfitAsync(id, ct)));
        staff.MapGet("/supplier-payments/{paymentId:int}/receipt", async (string id, int paymentId, ISupplierPaymentRepository repo, CancellationToken ct) =>
            await repo.GetReceiptAsync(id, paymentId, ct) is { } file ? Results.File(file.Content, file.ContentType, file.FileName) : Results.NotFound());

        manager.MapPost("/supplier-payments", async (string id, SupplierPaymentRequest request, CreateSupplierPaymentDue useCase, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var created = await useCase.HandleAsync(id, UserId(user),
                new SupplierPaymentCommand(request.SupplierId, request.SpecItemId, request.Description ?? "", request.Amount), ct);
            return Results.Created($"/api/wpsm/projects/{id}/supplier-payments/{created.Id}", created);
        });

        finance.MapPost("/supplier-payments/{paymentId:int}/pay-cash", async (string id, int paymentId, PaySupplierPaymentCash useCase, ClaimsPrincipal user, CancellationToken ct) =>
            OkOrNotFound(await useCase.HandleAsync(id, UserId(user), paymentId, ct)));
        finance.MapPost("/supplier-payments/{paymentId:int}/pay-bank", async (string id, int paymentId, HttpRequest request, PaySupplierPaymentBank useCase,
            ClaimsPrincipal user, CancellationToken ct) =>
        {
            if (!request.HasFormContentType) return Results.BadRequest(new { message = "Hãy gửi biểu mẫu kèm biên nhận chuyển khoản." });
            var form = await request.ReadFormAsync(ct);
            var file = form.Files.GetFile("file");
            if (file is null || file.Length is <= 0 or > ReceiptLimit) return Results.BadRequest(new { message = "Hãy chọn tệp PDF, JPG hoặc PNG tối đa 10 MB." });
            await using var buffer = new MemoryStream();
            await file.CopyToAsync(buffer, ct);
            return OkOrNotFound(await useCase.HandleAsync(id, UserId(user), paymentId, buffer.ToArray(), file.FileName, ct));
        }).DisableAntiforgery();
        return api;
    }
}

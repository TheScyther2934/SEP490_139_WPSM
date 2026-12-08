using System.Security.Claims;
using Application.Persistence;
using Application.UseCases.Payments;
using static API.Endpoints.EndpointHelpers;

namespace API.Endpoints;

// Payment administration: the Accountant and the Admin read the payment log and the receiving account; only the Admin changes the account.
public static class PaymentAdminEndpoints
{
    public static RouteGroupBuilder MapPaymentAdminEndpoints(this RouteGroupBuilder api)
    {
        var office = api.MapGroup("/admin").RequireAuthorization(policy => policy.RequireRole(Office));
        var admin = api.MapGroup("/admin").RequireAuthorization(policy => policy.RequireRole(AdminRole));

        office.MapGet("/payment-accounts", async (IPaymentReadRepository repo, CancellationToken ct) => Results.Ok(await repo.GetAccountsAsync(ct)));
        admin.MapPut("/payment-account", async (PaymentAccountCommand request, SetPaymentAccount useCase, IPaymentReadRepository repo, ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            await useCase.HandleAsync(request, UserId(user), ct);
            return Results.Ok(await repo.GetAccountsAsync(ct));
        });

        admin.MapPost("/payment-account/verify", async (VerifyPaymentAccount useCase, IPaymentReadRepository repo, CancellationToken ct) =>
        {
            await useCase.HandleAsync(ct);
            return Results.Ok(await repo.GetAccountsAsync(ct));
        });

        // SePay connection (Admin): masked status, set token / webhook secret (encrypted), try the token.
        admin.MapGet("/sepay-connection", async (ISepaySettingsStore store, ISecretProtector protector, CancellationToken ct) =>
            Results.Ok(SepayView(await store.GetAsync(ct), protector)));
        admin.MapPut("/sepay-connection", async (SepayConnectionCommand request, SetSepayConnection useCase, ISepaySettingsStore store, ISecretProtector protector,
            ClaimsPrincipal user, CancellationToken ct) =>
        {
            var accounts = await useCase.HandleAsync(request, UserId(user), ct);
            return Results.Ok(new { connection = SepayView(await store.GetAsync(ct), protector), accounts = accounts.Select(AccountView) });
        });
        admin.MapPost("/sepay-connection/test", async (TestSepayConnection useCase, CancellationToken ct) =>
            Results.Ok((await useCase.HandleAsync(ct)).Select(AccountView)));

        office.MapGet("/payment-logs", async (string? search, string? action, DateOnly? from, DateOnly? to, int? page, int? pageSize,
            IPaymentReadRepository repo, CancellationToken ct) =>
        {
            if (from is { } f && to is { } t && f > t) return Results.BadRequest(new { message = "Ngày bắt đầu phải trước hoặc bằng ngày kết thúc." });
            return Results.Ok(await repo.SearchLogsAsync(new PaymentLogQuery(search, action, from, to, page ?? 1, pageSize ?? 25), ct));
        });
        return api;
    }

    private static SepayConnectionView SepayView(SepayCredentials c, ISecretProtector protector) =>
        new(c.ApiToken is not null, Domain.Rules.SepayPolicy.Mask(c.ApiToken), c.TokenSource, c.WebhookSecret is not null, c.WebhookSecretSource,
            protector.IsReady, c.StoredButUnreadable, c.UpdatedAt, c.UpdatedByName);

    private static SepayAccountView AccountView(Domain.Rules.SepayLinkedAccount a) =>
        new(a.BankBin, a.BankShortName, a.AccountNumber, a.AccountHolder, a.Active, a.Label);
}

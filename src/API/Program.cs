using Application.UseCases.Payments;
using System.Security.Claims;
using System.Security.Cryptography;
using Hangfire;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Hangfire.PostgreSql;
using Npgsql;
using API;
using API.Endpoints;
using Application.Auth;
using Application.Persistence;
using Application.UseCases;
using Application.UseCases.AddonContracts;
using Application.UseCases.CoordinationSheets;
using Application.UseCases.CoordinationTasks;
using Application.UseCases.EventBooking;
using Application.UseCases.EventStages;
using Application.UseCases.Accounts;
using Application.UseCases.CoOperators;
using Application.UseCases.Settlement;
using Application.UseCases.Configuration;
using Application.UseCases.Halls;
using Application.UseCases.PostEvent;
using Application.UseCases.Resources;
using Application.UseCases.Suppliers;
using Infrastructure.UseCases;
using Infrastructure.Email;
using Infrastructure.Files;
using Infrastructure.Identity;
using Infrastructure.Jobs;
using Infrastructure.Persistence;
using Domain.Entities;
using Infrastructure.Persistence.Repositories;
using Domain.Enums;
using Domain.Services;
using Application.Dashboard;
using Application.DayOfTasks;
using Application.OverdueAlerts;
using Application.Events;
using Domain.Events;
using Infrastructure.Events;
using Infrastructure.Dashboard;
using Infrastructure.DayOfTasks;
using Infrastructure.OverdueAlerts;
using Infrastructure.Auditing;

// Must run before anything touches Npgsql (Hangfire connects at startup, before any DbContext exists):
// DateTime columns are "timestamp without time zone" holding UTC, see WpsmDbContext.
WpsmDbContext.UseLegacyTimestamps();
LoadDotEnv();
var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("WpsmDb");
// Audit log: every EF save writes AuditLogs rows with the signed-in user (system for jobs).
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IAuditActor, API.HttpAuditActor>();
builder.Services.AddScoped<AuditSaveChangesInterceptor>();
builder.Services.AddDbContext<WpsmDbContext>((services, options) => options.UseNpgsql(connectionString)
    .AddInterceptors(services.GetRequiredService<AuditSaveChangesInterceptor>()));
builder.Services.AddDataProtection();
builder.Services.AddScoped<ProjectReadModel>();
builder.Services.AddScoped<IProjectRepository, ProjectRepository>();
builder.Services.AddScoped<IEventFlowRepository, EventFlowRepository>();
builder.Services.AddScoped<IAddonContractRepository, AddonContractRepository>();
// Use cases (Application/UseCases): rules in Domain/Rules, data through these stores, one commit per use case.
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped<IEventMessages, EventMessages>();
builder.Services.AddScoped<ICoordinationSheetStore, CoordinationSheetStore>();
builder.Services.AddScoped<IAddonContractStore, AddonContractStore>();
builder.Services.AddScoped<IEventStageStore, EventStageStore>();
builder.Services.AddScoped<FreezeCoordinationSheet>();
builder.Services.AddScoped<SaveCoordinationSheetDraft>();
builder.Services.AddScoped<GenerateDepartmentSheets>();
builder.Services.AddScoped<CompileLockedDrafts>();
builder.Services.AddScoped<ICoordinationTaskStore, CoordinationTaskStore>();
builder.Services.AddScoped<GenerateCoordinationTasks>();
builder.Services.AddScoped<AddCoordinationTask>();
builder.Services.AddScoped<EditCoordinationTask>();
builder.Services.AddScoped<DeleteCoordinationTask>();
builder.Services.AddScoped<CompleteCoordinationTask>();
builder.Services.AddScoped<ReopenCoordinationTask>();
builder.Services.AddScoped<AddCoordinationProof>();
builder.Services.AddScoped<IEventBookingStore, EventBookingStore>();
builder.Services.AddScoped<BookEvent>();
builder.Services.AddScoped<ResendCustomerCredentials>();
builder.Services.AddScoped<RecordDepositReceipt>();
builder.Services.AddScoped<IResourceAllocationStore, ResourceAllocationStore>();
builder.Services.AddScoped<AllocateResource>();
builder.Services.AddScoped<UpdateResourceAllocation>();
builder.Services.AddScoped<ReleaseResourceAllocation>();
builder.Services.AddScoped<RequestResourceException>();
builder.Services.AddScoped<DecideExceptionRequest>();
builder.Services.AddScoped<IResourceCatalogStore, ResourceCatalogStore>();
builder.Services.AddScoped<AddResource>();
builder.Services.AddScoped<UpdateResource>();
builder.Services.AddScoped<SetResourceStatus>();
builder.Services.AddScoped<ReportResourceIssue>();
builder.Services.AddScoped<IPostEventStore, PostEventStore>();
builder.Services.AddScoped<SubmitRatings>();
builder.Services.AddScoped<FileComplaint>();
builder.Services.AddScoped<RespondToComplaint>();
builder.Services.AddScoped<ResolveEscalatedComplaint>();
builder.Services.AddScoped<IConfigurationStore, ConfigurationStore>();
builder.Services.AddScoped<AddCatalogItem>();
builder.Services.AddScoped<UpdateCatalogItem>();
builder.Services.AddScoped<SetCatalogItemStatus>();
builder.Services.AddScoped<UpdatePriceFrame>();
builder.Services.AddScoped<UpdateEventPolicies>();
builder.Services.AddScoped<IHallStore, HallStore>();
builder.Services.AddScoped<ListHalls>();
builder.Services.AddScoped<AddHall>();
builder.Services.AddScoped<UpdateHall>();
builder.Services.AddScoped<SetHallStatus>();
builder.Services.AddScoped<IPackageStore, PackageStore>();
builder.Services.AddScoped<ListPackages>();
builder.Services.AddScoped<SavePackage>();
builder.Services.AddScoped<IServiceCategoryStore, ServiceCategoryStore>();
// Payments: log, receiving account (Admin), reads.
builder.Services.AddScoped<IPaymentLog, PaymentLogWriter>();
builder.Services.AddScoped<IPaymentMessages, PaymentMessages>();
builder.Services.AddScoped<IPaymentAccountStore, PaymentAccountStore>();
builder.Services.AddScoped<SetPaymentAccount>();
// SePay: secrets encrypted with Payments:SecretsKey (same key on every API of the team), user API client.
builder.Services.AddSingleton<ISecretProtector, Infrastructure.Payments.AesGcmSecretProtector>();
builder.Services.AddScoped<ISepaySettingsStore, Infrastructure.Payments.SepaySettingsStore>();
builder.Services.AddHttpClient<ISepayClient, Infrastructure.Payments.SepayClient>(c =>
{
    c.BaseAddress = new Uri(Infrastructure.Payments.SepayClient.BaseAddress);
    c.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddScoped<SetSepayConnection>();
builder.Services.AddScoped<VerifyPaymentAccount>();
// SePay webhook: receive (signature, duplicate guard, raw transaction), match by transfer code; payment events pushed with SignalR.
builder.Services.AddScoped<IBankTransactionStore, BankTransactionStore>();
builder.Services.AddScoped<ReceiveSepayWebhook>();
builder.Services.AddScoped<MatchBankTransaction>();
builder.Services.AddScoped<IReconcileStore, BankTransactionStore>();
builder.Services.AddScoped<ReconcileSepay>();
builder.Services.AddScoped<Infrastructure.Payments.BankTransactionProcessor>();
builder.Services.AddScoped<SepayReconcileJob>();
builder.Services.AddSignalR();
builder.Services.AddScoped<IPaymentNotifier, API.Hubs.SignalRPaymentNotifier>();
// Behind ngrok (or any local reverse proxy) the caller's address and https come in X-Forwarded-*; only the loopback proxy is trusted (default).
builder.Services.Configure<Microsoft.AspNetCore.Builder.ForwardedHeadersOptions>(o =>
    o.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto);
// Accountant contracts: draft, deposit request with its way to pay (cash / counter transfer: hall held until the end of the day; transfer
// from home: the policy's days, customer account at once, event created by itself when the money arrives), deposit confirmed -> event; job.
builder.Services.AddScoped<Application.UseCases.ContractDrafts.IContractDraftStore, ContractDraftStore>();
builder.Services.AddScoped<IContractDraftRepository, ContractDraftRepository>();
builder.Services.AddScoped<Application.UseCases.ContractDrafts.SaveContractDraft>();
builder.Services.AddScoped<Application.UseCases.ContractDrafts.IssueDepositRequest>();
builder.Services.AddScoped<Application.UseCases.ContractDrafts.ChangeDepositOption>();
builder.Services.AddScoped<Application.UseCases.ContractDrafts.ConfirmDeposit>();
builder.Services.AddScoped<Application.UseCases.ContractDrafts.ConvertPaidDeposit>();
builder.Services.AddScoped<Application.UseCases.ContractDrafts.RecordAutoConvertFailure>();
builder.Services.AddScoped<Application.UseCases.ContractDrafts.CancelContractDraft>();
builder.Services.AddScoped<Application.UseCases.ContractDrafts.ExpireDepositRequests>();
builder.Services.AddScoped<Application.UseCases.ContractDrafts.RemindDepositTransfers>();
builder.Services.AddScoped<ExpireDepositRequestsJob>();
builder.Services.AddScoped<PaymentIssueReminderJob>();
builder.Services.AddScoped<TestSepayConnection>();
builder.Services.AddScoped<IPaymentReadRepository, PaymentReadRepository>();
builder.Services.AddScoped<ListServiceCategories>();
builder.Services.AddScoped<AddServiceCategory>();
builder.Services.AddScoped<UpdateServiceCategory>();
// Admin-configured rules that generate coordination tasks per service category (replaces CoordinationPlan's old hard-coded list).
builder.Services.AddScoped<ICoordinationTaskRuleStore, CoordinationTaskRuleStore>();
builder.Services.AddScoped<ListCoordinationTaskRules>();
builder.Services.AddScoped<AddCoordinationTaskRule>();
builder.Services.AddScoped<UpdateCoordinationTaskRule>();
builder.Services.AddScoped<DeleteCoordinationTaskRule>();
builder.Services.AddScoped<IAccountStore, AccountStore>();
builder.Services.AddScoped<IAccountMessages, AccountMessages>();
builder.Services.AddScoped<CreateStaffAccount>();
builder.Services.AddScoped<UpdateAccount>();
builder.Services.AddScoped<SetAccountStatus>();
builder.Services.AddScoped<ResetAccountPassword>();
builder.Services.AddScoped<UpdateProfile>();
builder.Services.AddScoped<ChangePassword>();
builder.Services.AddScoped<ICoOperatorStore, CoOperatorStore>();
builder.Services.AddScoped<AddCoOperator>();
builder.Services.AddScoped<RemoveCoOperator>();
builder.Services.AddScoped<ISettlementStore, SettlementStore>();
builder.Services.AddScoped<ISettlementDocuments, SettlementDocuments>();
builder.Services.AddScoped<IssueSettlementReceipt>();
// Settlement request (MSKTT): Manager reports operated → Accountant approves/returns → SePay match or cash by the Accountant.
builder.Services.AddScoped<ISettlementRequestStore, Infrastructure.UseCases.SettlementRequestStore>();
builder.Services.AddScoped<ISettlementMessages, Infrastructure.UseCases.SettlementMessages>();
builder.Services.AddScoped<ReportOperationsDone>();
builder.Services.AddScoped<ApproveSettlementRequest>();
builder.Services.AddScoped<ReturnSettlementRequest>();
builder.Services.AddScoped<CollectSettlementCash>();
builder.Services.AddScoped<CompletePaidSettlement>();
// Payment issues (step 4): the Accountant opens, takes, documents, closes, assigns transfers to a request, records refunds.
builder.Services.AddScoped<IPaymentIssueStore, Infrastructure.UseCases.PaymentIssueStore>();
builder.Services.AddScoped<IPaymentIssueMessages, Infrastructure.UseCases.PaymentIssueMessages>();
builder.Services.AddScoped<IPaymentIssueReads, PaymentIssueReads>();
builder.Services.AddScoped<OpenPaymentIssue>();
builder.Services.AddScoped<TakePaymentIssue>();
builder.Services.AddScoped<AddPaymentIssueEvidence>();
builder.Services.AddScoped<ResolvePaymentIssue>();
builder.Services.AddScoped<AssignTransferToRequest>();
builder.Services.AddScoped<RecordPaymentRefund>();
builder.Services.AddScoped<RemindCriticalPaymentIssues>();
builder.Services.AddScoped<IEventWorkStore, EventWorkStore>();
builder.Services.AddScoped<AddStageNote>();
builder.Services.AddScoped<CancelEvent>();
// One Manager per event (step 5): accept within 24 hours, Accountant reassigns before, handover after; co-operators only watch (gate below).
builder.Services.AddScoped<Application.UseCases.Assignments.IManagerAssignmentStore, Infrastructure.UseCases.ManagerAssignmentStore>();
builder.Services.AddScoped<Application.UseCases.Assignments.IManagerAssignmentMessages, Infrastructure.UseCases.ManagerAssignmentMessages>();
builder.Services.AddScoped<ManagerAssignmentReads>();
builder.Services.AddScoped<IManagerAssignmentReads>(sp => sp.GetRequiredService<ManagerAssignmentReads>());
builder.Services.AddScoped<IOperatorGate>(sp => sp.GetRequiredService<ManagerAssignmentReads>());
builder.Services.AddScoped<Application.UseCases.Assignments.AcceptManagerAssignment>();
builder.Services.AddScoped<Application.UseCases.Assignments.RefuseManagerAssignment>();
builder.Services.AddScoped<Application.UseCases.Assignments.ReassignManager>();
builder.Services.AddScoped<Application.UseCases.Assignments.RequestHandover>();
builder.Services.AddScoped<Application.UseCases.Assignments.CancelHandover>();
builder.Services.AddScoped<Application.UseCases.Assignments.ExpireManagerAssignments>();
builder.Services.AddScoped<ManagerAssignmentJob>();
builder.Services.AddScoped<IServiceAdjustmentStore, Infrastructure.UseCases.ServiceAdjustmentStore>();
builder.Services.AddScoped<IServiceAdjustmentMessages, Infrastructure.UseCases.ServiceAdjustmentMessages>();
builder.Services.AddScoped<IServiceAdjustmentReads, ServiceAdjustmentReads>();
builder.Services.AddScoped<ProposeServiceAdjustment>();
builder.Services.AddScoped<WithdrawServiceAdjustment>();
builder.Services.AddScoped<ConfirmServiceAdjustment>();
builder.Services.AddScoped<RejectServiceAdjustment>();
builder.Services.AddScoped<AddSupplierEvidence>();
builder.Services.AddScoped<RemoveSupplierEvidence>();
builder.Services.AddScoped<RemindSupplierDeadlines>();
builder.Services.AddScoped<CreateAddonContract>();
builder.Services.AddScoped<RemindAddonContract>();
builder.Services.AddScoped<CancelAddonContract>();
builder.Services.AddScoped<ConfirmAddonContract>();
builder.Services.AddScoped<LockDueEvents>();
builder.Services.AddScoped<ISupplierEvidenceRepository, SupplierEvidenceRepository>();
builder.Services.AddScoped<Infrastructure.Persistence.Repositories.SupplierRepository>();
builder.Services.AddScoped<ISupplierStore>(sp => sp.GetRequiredService<Infrastructure.Persistence.Repositories.SupplierRepository>());
builder.Services.AddScoped<ISupplierRepository>(sp => sp.GetRequiredService<Infrastructure.Persistence.Repositories.SupplierRepository>());
builder.Services.AddScoped<ISupplierPaymentRepository>(sp => sp.GetRequiredService<Infrastructure.Persistence.Repositories.SupplierRepository>());
builder.Services.AddScoped<CreateSupplier>();
builder.Services.AddScoped<EditSupplier>();
builder.Services.AddScoped<SetSupplierStatus>();
builder.Services.AddScoped<CreateSupplierPaymentDue>();
builder.Services.AddScoped<PaySupplierPaymentCash>();
builder.Services.AddScoped<PaySupplierPaymentBank>();
builder.Services.AddScoped<IConfigurationRepository, ConfigurationRepository>();
builder.Services.AddScoped<IAdminRepository, AdminRepository>();
builder.Services.AddScoped<IAccountProfileRepository, AccountProfileRepository>();
builder.Services.AddScoped<IWpsmPortalSnapshotReader, WpsmPortalSnapshotReader>();
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<IPasswordService, PasswordService>();
builder.Services.AddScoped<DevelopmentDatabaseSeeder>();
builder.Services.AddScoped<ICustomerDashboardRepository, CustomerDashboardRepository>();
builder.Services.AddScoped<ICustomerPaymentRepository, CustomerPaymentRepository>();
builder.Services.AddScoped<IManagerPaymentRepository, ManagerPaymentRepository>();
builder.Services.AddScoped<ISettlementRequestReads, SettlementRequestReads>();
builder.Services.AddScoped<IAdminProjectRepository, AdminProjectRepository>();
builder.Services.AddScoped<IAuditLogRepository, AuditLogRepository>();
builder.Services.AddScoped<IProjectManagerRepository, ProjectManagerRepository>();
builder.Services.AddScoped<INotificationRepository, NotificationRepository>();
builder.Services.AddScoped<IComplaintRatingRepository, ComplaintRatingRepository>();
builder.Services.AddScoped<ITokenService, JwtTokenService>();
builder.Services.AddScoped<IRefreshTokenService, RefreshTokenService>();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<SessionGuard>();
builder.Services.AddSingleton<PhotoLinks>();
// Report 4 use cases added on 2026-11-05 (docs/explain/sds-gaps.md).
builder.Services.AddSingleton<IPdfGenerator, Infrastructure.Pdf.QuestPdfGenerator>();
builder.Services.AddScoped<IBeoRepository, BeoRepository>();
builder.Services.AddScoped<IDayOfRepository, DayOfRepository>();
builder.Services.AddScoped<IResourceRepository, ResourceRepository>();
builder.Services.AddScoped<IConfigurationAdminRepository, ConfigurationAdminRepository>();
builder.Services.AddScoped<IUserAccountRepository, UserAccountRepository>();

// SDS III.1.1: HS256 with a 256-bit secret from User Secrets or the environment.
var jwtSecret = builder.Configuration["Jwt:Secret"];
if (string.IsNullOrWhiteSpace(jwtSecret))
{
    if (!builder.Environment.IsDevelopment()) throw new InvalidOperationException("Thiếu Jwt:Secret. Hãy cấu hình bằng User Secrets hoặc biến môi trường.");
    jwtSecret = RandomNumberGenerator.GetHexString(64);
}
builder.Services.AddSingleton(new JwtOptions { Secret = jwtSecret });

var signingKey = builder.Configuration["Files:SigningKey"];
if (string.IsNullOrWhiteSpace(signingKey))
{
    if (!builder.Environment.IsDevelopment()) throw new InvalidOperationException("Thiếu Files:SigningKey. Hãy cấu hình bằng User Secrets hoặc biến môi trường.");
    signingKey = RandomNumberGenerator.GetHexString(64);
}
var appDataPath = Path.Combine(builder.Environment.ContentRootPath, "App_Data");
builder.Services.AddSingleton(new FileStorageOptions
{
    RootPath = builder.Configuration["Files:RootPath"] ?? Path.Combine(appDataPath, "files"),
    SigningKey = signingKey
});
builder.Services.AddSingleton(new EmailOptions
{
    Host = builder.Configuration["Smtp:Host"],
    Port = builder.Configuration.GetValue("Smtp:Port", 587),
    User = builder.Configuration["Smtp:User"],
    Password = builder.Configuration["Smtp:Password"],
    EnableSsl = builder.Configuration.GetValue("Smtp:EnableSsl", true),
    // Brevo SMTP relay: Smtp:From must be a sender verified in Brevo (Smtp:User is the SMTP login, not a mailbox).
    // The Smtp:User fallback only suits providers where the login is the mailbox (e.g. Gmail).
    From = builder.Configuration["Smtp:From"] ?? builder.Configuration["Smtp:User"] ?? "no-reply@wpsm.local",
    PickupDirectory = builder.Configuration["Smtp:PickupDirectory"] ?? (builder.Environment.IsDevelopment() ? Path.Combine(appDataPath, "mail") : null),
    WebhookSecret = builder.Configuration["Smtp:WebhookSecret"],
    PublicBaseUrl = builder.Configuration["Wpsm:PublicBaseUrl"] ?? "http://localhost:5173"
});
// Files: Cloudinary when Cloudinary__CloudName/ApiKey/ApiSecret are set (src/API/.env), else the local disk (development).
// Each environment has its own folder in the account (wpsm/dev, wpsm/prod) so they never mix.
var cloudinary = new CloudinaryOptions
{
    CloudName = builder.Configuration["Cloudinary:CloudName"],
    ApiKey = builder.Configuration["Cloudinary:ApiKey"],
    ApiSecret = builder.Configuration["Cloudinary:ApiSecret"],
    Folder = builder.Configuration["Cloudinary:Folder"] ?? (builder.Environment.IsProduction() ? "wpsm/prod" : "wpsm/dev")
};
if (cloudinary.IsConfigured)
    builder.Services.AddSingleton<IFileStorage>(_ => new CloudinaryFileStorage(cloudinary, new HttpClient { Timeout = TimeSpan.FromSeconds(60) }));
else
    builder.Services.AddSingleton<IFileStorage, LocalDiskFileStorage>();
builder.Services.AddScoped<IFileService, FileService>();
builder.Services.AddScoped<IEmailOutbox, EmailOutbox>();
builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
builder.Services.AddScoped<IEmailDeliveryService, EmailDeliveryService>();
builder.Services.AddScoped<EmailDispatchJob>();
builder.Services.AddScoped<BeoCompilationJob>();
builder.Services.AddScoped<EventStageJob>();
builder.Services.AddScoped<FileCleanupJob>();
builder.Services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
builder.Services.AddScoped<IDomainEventHandler<DayOfTaskOverdueEvent>, DayOfTaskOverdueEventHandler>();
builder.Services.AddScoped<ILoadDayOfTimelineService, LoadDayOfTimelineService>();
builder.Services.AddScoped<LoadDayOfTimelineJob>();
builder.Services.AddScoped<IDetectOverdueTasksService, DetectOverdueTasksService>();
builder.Services.AddScoped<DetectOverdueTasksJob>();
builder.Services.AddScoped<IManagerOverdueAlertService, ManagerOverdueAlertService>();
builder.Services.AddScoped<IManagerDashboardService, ManagerDashboardService>();

var backgroundJobsEnabled = builder.Configuration.GetValue("Hangfire:Enabled", true) && !string.IsNullOrWhiteSpace(connectionString);
if (backgroundJobsEnabled)
{
    builder.Services.AddHangfire(config => config.UseSimpleAssemblyNameTypeSerializer().UseRecommendedSerializerSettings()
        .UsePostgreSqlStorage(storage => storage.UseNpgsqlConnection(connectionString)));
    builder.Services.AddHangfireServer(options => options.WorkerCount = 2);
}

// React uses JWT access tokens and an HttpOnly rotating refresh-token cookie.
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
.AddJwtBearer(options =>
{
    options.MapInboundClaims = false;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = JwtOptions.Issuer,
        ValidAudience = JwtOptions.Audience,
        IssuerSigningKey = JwtTokenService.SigningKey(jwtSecret),
        ClockSkew = TimeSpan.FromSeconds(30)
    };
    // Re-express the short JWT claims with the claim types the endpoints already read.
    options.Events = new JwtBearerEvents
    {
        // Browsers cannot set headers on the SignalR WebSocket: the access token comes in the query string for the hubs only.
        OnMessageReceived = context =>
        {
            var token = context.Request.Query["access_token"];
            if (!string.IsNullOrEmpty(token) && context.HttpContext.Request.Path.StartsWithSegments("/hubs")) context.Token = token;
            return Task.CompletedTask;
        },
        OnTokenValidated = async context =>
        {
            var token = context.Principal!;
            // Device session still open? (tokens issued before sessions existed carry no sid and simply expire)
            var sessionId = SessionGuard.SessionOf(token);
            if (sessionId is { } sid && !await context.HttpContext.RequestServices.GetRequiredService<SessionGuard>()
                    .IsActiveAsync(sid, context.HttpContext.RequestServices.GetRequiredService<IRefreshTokenService>(), context.HttpContext.RequestAborted))
            {
                context.Fail("Phiên đăng nhập trên thiết bị này đã kết thúc.");
                return;
            }
            var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, token.FindFirstValue("sub") ?? ""),
                new Claim(ClaimTypes.Name, token.FindFirstValue("email") ?? ""),
                new Claim(ClaimTypes.Role, token.FindFirstValue("role") ?? ""),
                new Claim("FullName", token.FindFirstValue("name") ?? ""),
                new Claim("MustChangePassword", token.FindFirstValue(JwtTokenService.MustChangePasswordClaim) == "true" ? bool.TrueString : bool.FalseString)
            ], JwtBearerDefaults.AuthenticationScheme);
            if (sessionId is { } current) identity.AddClaim(new Claim(JwtTokenService.SessionClaim, current.ToString("N")));
            context.Principal = new ClaimsPrincipal(identity);
        }
    };
});
builder.Services.AddAuthorization();
// SDS III.1.1: at most 5 sign-in attempts per minute per client.
// Auth:SignInPermitLimit only exists so the e2e run (every suite from one IP) can raise it.
var signInPermitLimit = builder.Configuration.GetValue("Auth:SignInPermitLimit", 5);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(AuthEndpoints.SignInRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = signInPermitLimit, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
});
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins("http://localhost:5173")
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

var app = builder.Build();
{
    // Which email transport is active, without secret values (EMAIL-SMTP): helps diagnose provider configuration.
    var mail = app.Services.GetRequiredService<EmailOptions>();
    if (!string.IsNullOrWhiteSpace(mail.Host))
        app.Logger.LogInformation("Email: SMTP {Host}:{Port} SSL={Ssl} user={User} password={HasPassword} from={From}",
            mail.Host, mail.Port, mail.EnableSsl, string.IsNullOrWhiteSpace(mail.User) ? "(none)" : mail.User,
            string.IsNullOrEmpty(mail.Password) ? "(none)" : "set", mail.From);
    else
        // Loud on purpose: a run without SMTP (e.g. Smtp__Host=" " for tests) once went unnoticed for two days while customers got no email.
        app.Logger.LogWarning("""

            ************************************************************************************
            *  EMAIL IS NOT SENT: no Smtp:Host. Messages are only saved as .eml files in        *
            *  {Directory} and marked "Saved" (not "Sent"). Nobody receives them.
            *  Set Smtp__Host/Smtp__User/Smtp__Password in src/API/.env to send real email.    *
            ************************************************************************************
            """, mail.PickupDirectory ?? "(none)");
    app.Logger.LogInformation(cloudinary.IsConfigured ? "Files: Cloudinary {Cloud}, folder {Folder}" : "Files: local disk (Cloudinary not configured)", cloudinary.CloudName, cloudinary.Folder);
}
// The service categories in force (A-22). Without the table (migration not applied yet) the built-in list stays.
try
{
    await using var categoryScope = app.Services.CreateAsyncScope();
    await ServiceCategoryStore.LoadAsync(categoryScope.ServiceProvider.GetRequiredService<WpsmDbContext>());
}
catch (Exception ex)
{
    app.Logger.LogWarning(ex, "Service categories not loaded from the database; using the built-in list. Run the pending migrations.");
}
if (app.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("Wpsm:SeedDevelopmentData", true))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<DevelopmentDatabaseSeeder>().SeedAsync();
}
// First Admin: while none is active, the Accountant account whose email is Wpsm:AdminEmail (.env) is promoted. Never fatal.
try
{
    await using var adminScope = app.Services.CreateAsyncScope();
    await AdminBootstrap.EnsureAsync(adminScope.ServiceProvider.GetRequiredService<WpsmDbContext>(),
        builder.Configuration["Wpsm:AdminEmail"] ?? builder.Configuration["Wpsm:SuperAdminEmail"], app.Logger);
}
catch (Exception ex)
{
    app.Logger.LogWarning(ex, "Admin bootstrap skipped. Run the pending migrations.");
}
if (backgroundJobsEnabled)
{
    var recurringJobs = app.Services.GetRequiredService<IRecurringJobManager>();
    recurringJobs.AddOrUpdate<EmailDispatchJob>("job-07-email-dispatch", job => job.RunAsync(CancellationToken.None), "*/1 * * * *");
    // Deposit requests past their 3-day hall hold (and the grace period) are cancelled and the slot freed.
    recurringJobs.AddOrUpdate<ExpireDepositRequestsJob>("job-09-expire-deposit-requests", job => job.RunAsync(CancellationToken.None), "*/15 * * * *");
    // Critical payment issues open for more than 24 hours are reminded to the accountants.
    // Requests to take an event not answered within 24 hours expire; the Accountants choose another Manager.
    recurringJobs.AddOrUpdate<ManagerAssignmentJob>("job-11-manager-assignments", job => job.RunAsync(CancellationToken.None), "*/15 * * * *");
    recurringJobs.AddOrUpdate<SepayReconcileJob>("job-12-sepay-reconcile", job => job.RunAsync(CancellationToken.None), "5 * * * *");
    recurringJobs.AddOrUpdate<PaymentIssueReminderJob>("job-10-payment-issue-reminders", job => job.RunAsync(CancellationToken.None), "0 * * * *");
    // Stage 3 starts at 00:05: lock events on their lock date, remind operators past the supplier deadline.
    recurringJobs.AddOrUpdate<EventStageJob>(
        "job-01-event-stages",
        job => job.ExecuteAsync(CancellationToken.None),
        "5 0 * * *",
        new RecurringJobOptions { TimeZone = VietnamTime.VietnamTimeZone });
    recurringJobs.AddOrUpdate<BeoCompilationJob>("job-03-compile-beo-draft", job => job.RunAsync(CancellationToken.None), "0 7 * * *",
        new RecurringJobOptions { TimeZone = VietnamTime.VietnamTimeZone });
    recurringJobs.AddOrUpdate<LoadDayOfTimelineJob>(
        "job-04-load-day-of-timeline",
        job => job.ExecuteAsync(),
        "0 6 * * *",
        new RecurringJobOptions { TimeZone = VietnamTime.VietnamTimeZone });
    recurringJobs.AddOrUpdate<DetectOverdueTasksJob>(
        "job-05-detect-overdue-tasks",
        job => job.RunAsync(CancellationToken.None),
        "*/1 * * * *",
        new RecurringJobOptions { TimeZone = VietnamTime.VietnamTimeZone });
    // Sundays 03:00: storage files no table refers to (kept files are never deleted).
    recurringJobs.AddOrUpdate<FileCleanupJob>("job-08-file-cleanup", job => job.RunAsync(CancellationToken.None), "0 3 * * 0",
        new RecurringJobOptions { TimeZone = VietnamTime.VietnamTimeZone });

    // Schedules left in Hangfire storage by earlier builds (removed OperationsJobs, roadmap reminders, T-30 payment request, old e-mail id).
    // Hangfire keeps recurring jobs across restarts, so without this they would keep running next to the jobs above.
    foreach (var legacyId in new[] { "job-01-roadmap-reminders", "job-02-t30-payment", "job-03-beo-draft", "job-04-load-day-of", "job-05-overdue",
                 "JOB-07-dispatch-emails", "job-01-roadmap-milestone-reminders", "job-02-t30-payment-request",
                 // Settlement invoices are no longer issued by date: the Manager reports the event operated, the Accountant approves.
                 "job-06-final-settlement" })
        recurringJobs.RemoveIfExists(legacyId);
}

app.UseForwardedHeaders();
app.UseCors();
app.Use(async (context, next) =>
{
    try { await next(); }
    catch (KeyNotFoundException ex) when (!context.Response.HasStarted)
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        await context.Response.WriteAsJsonAsync(new { message = ex.Message });
    }
    catch (InvalidOperationException ex) when (!context.Response.HasStarted)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsJsonAsync(new { message = ex.Message });
    }
    catch (DbUpdateException ex) when (!context.Response.HasStarted)
    {
        app.Logger.LogWarning(ex, "WPSM data change violated a database constraint.");
        context.Response.StatusCode = StatusCodes.Status409Conflict;
        await context.Response.WriteAsJsonAsync(new { message = "Dữ liệu xung đột với quy tắc database. Kiểm tra mã, email, lịch sảnh và các ràng buộc liên quan." });
    }
    catch (NpgsqlException ex) when (!context.Response.HasStarted)
    {
        app.Logger.LogError(ex, "WPSM database request failed.");
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        await context.Response.WriteAsJsonAsync(new { message = "Không kết nối được database. Kiểm tra kết nối Supabase (ConnectionStrings:WpsmDb)." });
    }
});
app.UseResponseCompression();
app.UseHttpsRedirection();
// Built React client (src/Client -> wwwroot) is served from the same origin as the API.
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        if (ctx.Context.Request.Path.StartsWithSegments("/assets"))
        {
            ctx.Context.Response.Headers.CacheControl = "public,max-age=31536000,immutable";
        }
        else if (ctx.File.Name.Equals("index.html", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.Headers.CacheControl = "no-cache";
        }
    }
});
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
// One Manager per event (payment flow step 5): a Manager changes an event only once they accepted it as the Manager in charge.
// Co-operators only watch. Reads, and answering a request to take the event, stay open.
app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value ?? "";
    if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method) && !HttpMethods.IsOptions(context.Request.Method)
        && context.User.IsInRole("Manager") && path.StartsWith("/api/wpsm/projects/", StringComparison.OrdinalIgnoreCase))
    {
        var parts = path["/api/wpsm/projects/".Length..].Split('/', StringSplitOptions.RemoveEmptyEntries);
        var answering = parts.Length >= 2 && parts[1] is "assignment" or "handover";
        if (parts.Length >= 2 && !answering && int.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var managerId))
        {
            var refusal = await context.RequestServices.GetRequiredService<IOperatorGate>().RefusalAsync(Uri.UnescapeDataString(parts[0]), managerId, context.RequestAborted);
            if (!string.IsNullOrEmpty(refusal))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new { message = refusal });
                return;
            }
        }
    }
    await next();
});

app.MapWpsmApi();
app.MapHub<API.Hubs.PaymentHub>(API.Hubs.PaymentHub.Path);
app.MapSpaFallback();

// Merges have repeatedly mapped the same route twice, which only fails when the route is called (AmbiguousMatchException).
// In Development refuse to start instead, naming the duplicates.
if (app.Environment.IsDevelopment())
{
    var duplicates = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints).OfType<RouteEndpoint>()
        .SelectMany(e => (e.Metadata.GetMetadata<Microsoft.AspNetCore.Routing.HttpMethodMetadata>()?.HttpMethods ?? ["*"])
            .Select(method => $"{method} /{e.RoutePattern.RawText?.Trim('/')}"))
        .GroupBy(route => route, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
    if (duplicates.Count > 0)
        throw new InvalidOperationException("Duplicate API routes (each must be mapped once): " + string.Join(", ", duplicates));
}

app.Run();

// Local secrets from src/API/.env (git-ignored; template: src/API/.env.example), e.g. Cloudinary__ApiSecret=...
// Keys use "__" for nesting like any environment variable. Real environment variables win (server deploys), and empty
// values are skipped so a blank line in the template never hides a value kept in User Secrets.
static void LoadDotEnv()
{
    var cwd = Directory.GetCurrentDirectory();
    var path = new[] { Path.Combine(cwd, ".env"), Path.Combine(cwd, "src", "API", ".env") }.FirstOrDefault(File.Exists);
    if (path is null) return;
    foreach (var (key, value) in DotNetEnv.Env.Load(path, new DotNetEnv.LoadOptions(setEnvVars: false)))
        if (!string.IsNullOrWhiteSpace(value) && Environment.GetEnvironmentVariable(key) is null)
            Environment.SetEnvironmentVariable(key, value);
}


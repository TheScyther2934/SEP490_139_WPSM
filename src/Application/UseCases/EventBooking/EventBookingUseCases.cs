using Application.Auth;
using Application.Persistence;
using Domain.Entities;
using Domain.Rules;
using Domain.Services;

namespace Application.UseCases.EventBooking;

/// <summary>Data access for signing an event and its deposit; implemented in Infrastructure. Entities come back tracked.</summary>
public interface IEventBookingStore
{
    Task<bool> IsActiveManagerAsync(int managerId, CancellationToken cancellationToken = default);
    Task<Hall?> GetActiveHallAsync(string name, CancellationToken cancellationToken = default);
    Task<Slot?> GetSlotAsync(int hallId, string slotName, CancellationToken cancellationToken = default);
    /// <summary>The combo, untracked, or null.</summary>
    Task<ServicePackage?> GetPackageAsync(int packageId, CancellationToken cancellationToken = default);
    /// <summary>True when an event that is not cancelled already uses this slot on this date.</summary>
    Task<bool> IsSlotTakenAsync(int slotId, DateOnly eventDate, CancellationToken cancellationToken = default);
    /// <summary>The policy in force today and the effective date of its newest row (null: built-in defaults).</summary>
    Task<(EventPolicy Policy, DateOnly? EffectiveFrom)> GetPolicyInForceAsync(CancellationToken cancellationToken = default);
    /// <summary>Names of the requested services that are active (missing ids are inactive or unknown).</summary>
    Task<IReadOnlyDictionary<int, string>> GetActiveServiceNamesAsync(IReadOnlyCollection<int> catalogItemIds, CancellationToken cancellationToken = default);
    /// <summary>The price frame in force on <paramref name="day"/> for each service that has one.</summary>
    /// <summary>The active service of category "Hall" that hall rent lines are booked on (lowest id), or null when there is none.</summary>
    Task<int?> GetHallServiceIdAsync(CancellationToken cancellationToken = default);
    /// <summary>True when one of these services is of category "Hall" (the hall line is added by the use case, not by hand).</summary>
    Task<bool> AnyHallServiceAsync(IReadOnlyCollection<int> catalogItemIds, CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<int, PriceRange>> GetPriceFramesAsync(IReadOnlyCollection<int> catalogItemIds, DateOnly day, CancellationToken cancellationToken = default);
    Task<User?> FindUserByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> GetProjectCodesAsync(string prefix, CancellationToken cancellationToken = default);
    void Add(WeddingProject project);
    /// <summary>The request to the chosen Manager to accept the new event (24 hours).</summary>
    void Add(ManagerAssignment assignment);
    /// <summary>The event with its customer, when <paramref name="managerId"/> operates it (creator or active co-manager).</summary>
    Task<WeddingProject?> GetOperatedEventAsync(string projectCode, int managerId, CancellationToken cancellationToken = default);
    /// <summary>The deposit payment with its event and customer.</summary>
    Task<Payment?> GetDepositAsync(string projectCode, CancellationToken cancellationToken = default);
}

internal static class Parties
{
    public static EventParty Of(WeddingProject project, User customer) =>
        new(project.ProjectId, project.ProjectCode, project.Status, project.EventDate, customer.UserId, customer.FullName, customer.Email);
}

/// <summary>Everything checked for an event before it is created: customer, hall, slot, date, lines with descriptions, value, deposit, policy.</summary>
public sealed record BookingPlan(BookingCustomer Customer, Hall Hall, Slot Slot, DateOnly EventDate, IReadOnlyList<(BookingLine Line, string Description)> Lines,
    decimal ContractValue, decimal Deposit, EventPolicy Policy, DateOnly? PolicyEffectiveFrom, int? PackageId, int? TableCount);

/// <summary>
/// Checks a contract form (UC-03 rules) without saving anything: customer, hall and slot, combo and tables, booking window, services and
/// their price frames on <paramref name="priceDay"/>, deposit. Used to sign directly and, in the accountant flow, to save a draft, to issue
/// its deposit request and to create the event once paid (then with the prices and the deposit frozen at issue).
/// </summary>
public sealed class EventBookingPlanner(IEventBookingStore store)
{
    public async Task<BookingPlan> PlanAsync(CreateProjectCommand command, DateOnly priceDay, bool checkPolicyStamp, decimal? frozenDeposit = null,
        CancellationToken cancellationToken = default)
    {
        var customer = EventBookingPolicy.ValidateCustomer(command.CoupleName, command.CustomerEmail, command.CustomerPhone);
        var hall = await store.GetActiveHallAsync((command.Hall ?? "").Trim(), cancellationToken)
            ?? throw new BusinessRuleException("Không tìm thấy sảnh đang hoạt động. Hãy kiểm tra danh mục sảnh trong database.");
        var slot = await store.GetSlotAsync(hall.HallId, EventBookingPolicy.NormalizeSlot(command.Slot), cancellationToken)
            ?? throw new BusinessRuleException("Ca tiệc không tồn tại cho sảnh đã chọn.");
        // A combo (any hall) must be on; the tables follow the hall capacity. Tables are required with a combo
        // (the form always sends them); older API clients without a combo may leave them out.
        if (command.PackageId is { } packageId)
        {
            var package = await store.GetPackageAsync(packageId, cancellationToken);
            PackagePolicy.EnsureOffered(package is not null, package?.IsActive ?? false);
        }
        if (command.PackageId is not null || command.TableCount is not null)
            PackagePolicy.EnsureTableCount(command.TableCount, hall.MinCapacity, hall.MaxCapacity, hall.Name);

        var (policy, policyEffectiveFrom) = await store.GetPolicyInForceAsync(cancellationToken);
        if (checkPolicyStamp) EventBookingPolicy.EnsurePolicyUnchanged(command.PolicyStamp, policy);
        EventBookingPolicy.EnsureBookingDate(command.EventDate, priceDay, policy);
        var chosen = (command.Items ?? []).Select(i => new BookingLine(i.CatalogItemId, i.Description, i.Quantity, i.UnitPrice)).ToList();
        var ids = chosen.Select(l => l.CatalogItemId).Distinct().ToArray();
        if (await store.AnyHallServiceAsync(ids, cancellationToken)) throw new BusinessRuleException(EventBookingPolicy.HallAddedByHand);
        var hallServiceId = await store.GetHallServiceIdAsync(cancellationToken) ?? throw new BusinessRuleException(EventBookingPolicy.NoHallService);
        // The hall line comes first and is priced from the hall, so it skips the price frames of the chosen services.
        var lines = chosen.Prepend(EventBookingPolicy.HallLine(hallServiceId, hall.Name, hall.BasePrice)).ToList();
        EventBookingPolicy.ValidateLines(lines);
        var names = await store.GetActiveServiceNamesAsync(ids, cancellationToken);
        if (names.Count != ids.Length) throw new BusinessRuleException("Có dịch vụ không còn hoạt động trong bảng dịch vụ.");
        var frames = await store.GetPriceFramesAsync(ids, priceDay, cancellationToken);
        foreach (var line in lines)
            if (frames.TryGetValue(line.CatalogItemId, out var frame)) EventBookingPolicy.EnsurePriceInRange(names[line.CatalogItemId], line.UnitPrice, frame);
        var value = EventBookingPolicy.ContractValue(lines);
        var deposit = frozenDeposit ?? EventBookingPolicy.Deposit(value, command.DepositAmount, policy);
        var described = lines.Select(l => (l, string.IsNullOrWhiteSpace(l.Description) ? names[l.CatalogItemId] : l.Description.Trim())).ToList();
        return new BookingPlan(customer, hall, slot, command.EventDate, described, value, deposit, policy, policyEffectiveFrom, command.PackageId, command.TableCount);
    }
}

/// <summary>Creates a planned event: the customer account (new, or an existing customer reactivated), the event code, the event itself.</summary>
public sealed class EventCreator(IEventBookingStore store, IPasswordService passwords, IUnitOfWork unitOfWork)
{
    /// <summary>Saves once so the event and the account have their keys. The caller owns the transaction.</summary>
    public async Task<(WeddingProject Project, User Account, string? TemporaryPassword)> CreateAsync(BookingPlan plan, int managerId, string paymentMethod,
        int? createdBy = null, PaidDeposit? paid = null, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        string? temporaryPassword = null;
        var account = await store.FindUserByEmailAsync(plan.Customer.Email, cancellationToken);
        if (account is not null) account.PrepareForNewBooking();
        else
        {
            temporaryPassword = passwords.NewTemporaryPassword();
            account = User.NewCustomer(plan.Customer, passwords.Hash(temporaryPassword), now);
        }
        var code = EventBookingPolicy.NextProjectCode(now.Year, await store.GetProjectCodesAsync($"WPSM-{now.Year}-", cancellationToken));
        var project = WeddingProject.Book(code, account, managerId, plan.Hall.HallId, plan.Slot.SlotId, plan.EventDate, plan.Lines, plan.Deposit, paymentMethod, now,
            VietnamTime.GetVietnamToday(), EventTerms.Capture(plan.Policy, plan.PolicyEffectiveFrom, now), plan.PackageId, plan.TableCount, createdBy, paid);
        store.Add(project);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (project, account, temporaryPassword);
    }
}

/// <summary>
/// Use case (M-03, UC-03): sign an event directly. Older flow, kept for tests and data tools: the screens use the contract drafts of the
/// accountant. Checks the customer, the slot, the booking window, the services and their price frames and the deposit; creates the customer
/// account when needed (temporary password by email) and the event in stage 2.
/// </summary>
public sealed class BookEvent(IEventBookingStore store, IPasswordService passwords, IEventMessages messages, IUnitOfWork unitOfWork, IProjectRepository projects)
{
    public async Task<CreatedProjectView> HandleAsync(CreateProjectCommand command, int managerId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        if (!await store.IsActiveManagerAsync(managerId, cancellationToken))
            throw new BusinessRuleException("Tài khoản quản lý không hợp lệ hoặc đã bị vô hiệu hóa.");
        EventBookingPolicy.EnsurePaymentMethod(command.PaymentMethod);
        var plan = await new EventBookingPlanner(store).PlanAsync(command, VietnamTime.GetVietnamToday(), checkPolicyStamp: true, cancellationToken: cancellationToken);
        EventBookingPolicy.EnsureSlotFree(await store.IsSlotTakenAsync(plan.Slot.SlotId, command.EventDate, cancellationToken));

        var (project, account, temporaryPassword) = await new EventCreator(store, passwords, unitOfWork)
            .CreateAsync(plan, managerId, command.PaymentMethod!, cancellationToken: cancellationToken);
        await messages.EventBookedAsync(Parties.Of(project, account), command.PaymentMethod == EventBookingPolicy.Cash, temporaryPassword, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var view = await projects.GetProjectAsync(project.ProjectCode, cancellationToken) ?? throw new InvalidOperationException("Sự kiện vừa tạo không đọc lại được.");
        return new CreatedProjectView(view, temporaryPassword);
    }
}

/// <summary>Use case: a new temporary password for a customer who has never signed in, sent by email. Returns null when the event is not found.</summary>
public sealed class ResendCustomerCredentials(IEventBookingStore store, IPasswordService passwords, IEventMessages messages, IUnitOfWork unitOfWork)
{
    public async Task<string?> HandleAsync(string projectCode, int managerId, CancellationToken cancellationToken = default)
    {
        var project = await store.GetOperatedEventAsync(projectCode, managerId, cancellationToken);
        if (project is null) return null;
        var temporaryPassword = passwords.NewTemporaryPassword();
        project.Customer.ResetTemporaryPassword(passwords.Hash(temporaryPassword));
        await messages.CredentialsResentAsync(Parties.Of(project, project.Customer), temporaryPassword, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return temporaryPassword;
    }
}

/// <summary>Use case (M-03): the creator records the bank receipt of the deposit (already stored). False when the event or its deposit is not theirs.</summary>
public sealed class RecordDepositReceipt(IEventBookingStore store, IEventMessages messages, IUnitOfWork unitOfWork)
{
    public async Task<bool> HandleAsync(string projectCode, int managerId, StoredFileView receipt, CancellationToken cancellationToken = default)
    {
        var deposit = await store.GetDepositAsync(projectCode, cancellationToken);
        if (deposit is null || deposit.Project.ManagerId != managerId) return false;
        deposit.RecordBankReceipt(receipt.StorageKey, receipt.OriginalName, receipt.ContentType, managerId, VietnamTime.GetVietnamToday());
        await messages.DepositReceiptRecordedAsync(Parties.Of(deposit.Project, deposit.Project.Customer), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

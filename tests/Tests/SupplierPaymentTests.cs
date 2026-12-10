using Application.Persistence;
using Application.UseCases.Suppliers;
using Domain.Entities;
using Domain.Rules;
using Infrastructure.Persistence;
using Infrastructure.Persistence.Repositories;
using Infrastructure.UseCases;
using Xunit;

namespace Tests;

/// <summary>
/// SUPPLIER-PAYMENT (outside the SRS): danh mục nhà cung cấp, chi phí trả nhà cung cấp theo dòng dịch vụ
/// (Manager ghi Due, Kế toán/Admin xác nhận Paid) và báo cáo lợi nhuận dự kiến của một sự kiện.
/// </summary>
public sealed class SupplierPaymentTests
{
    private const int ManagerId = 2;
    private const int AccountantId = 3;
    private readonly WpsmDbContext _db = TestFixtures.NewDb();

    // ── Rules without a database ────────────────────────────────────────────

    [Fact]
    public void A_supplier_needs_a_name_and_a_service_type_and_only_Active_or_Inactive_is_a_valid_status()
    {
        Assert.Throws<BusinessRuleException>(() => SupplierPolicy.ValidateDetails(" ", null, "Hoa"));
        Assert.Throws<BusinessRuleException>(() => SupplierPolicy.ValidateDetails("Hoa Lan Anh", null, " "));
        var (name, phone, type) = SupplierPolicy.ValidateDetails(" Hoa Lan Anh ", " 0901234567 ", " Hoa tươi ");
        Assert.Equal(("Hoa Lan Anh", "0901234567", "Hoa tươi"), (name, phone, type));
        Assert.Throws<BusinessRuleException>(() => SupplierPolicy.ValidateStatus("Suspended"));
        Assert.Equal("Inactive", SupplierPolicy.ValidateStatus("Inactive"));
    }

    [Fact]
    public void A_cost_line_must_point_to_exactly_one_service_line_and_have_a_positive_amount()
    {
        Assert.Throws<BusinessRuleException>(() => SupplierPolicy.ValidateLine(null, null));
        Assert.Throws<BusinessRuleException>(() => SupplierPolicy.ValidateLine(5, 7));
        SupplierPolicy.ValidateLine(5, null);
        SupplierPolicy.ValidateLine(null, 7);
        Assert.Throws<BusinessRuleException>(() => SupplierPolicy.ValidateAmount("Đặt cọc hoa", 0));
        Assert.Throws<BusinessRuleException>(() => SupplierPolicy.ValidateAmount(" ", 100_000));
        var (description, amount) = SupplierPolicy.ValidateAmount(" Đặt cọc hoa ", 500_000);
        Assert.Equal(("Đặt cọc hoa", 500_000m), (description, amount));
    }

    [Fact]
    public void Paying_twice_is_refused_and_cash_needs_no_receipt_while_bank_keeps_it()
    {
        var due = SupplierPayment.CreateDue(1, 1, 10, null, "Đặt cọc hoa", 500_000, ManagerId, DateTime.UtcNow);
        Assert.Equal("Due", due.Status);
        due.PayCash(AccountantId, TestFixtures.Today);
        Assert.Equal("Paid", due.Status);
        Assert.Equal(EventBookingPolicy.Cash, due.PaymentMethod);
        Assert.Null(due.ReceiptFilePath);
        Assert.Throws<BusinessRuleException>(() => due.PayCash(AccountantId, TestFixtures.Today));

        var bank = SupplierPayment.CreateDue(1, 1, 10, null, "In thiếp mời", 1_000_000, ManagerId, DateTime.UtcNow);
        bank.PayBank("suppliers/1.pdf", "bien-nhan.pdf", "application/pdf", AccountantId, TestFixtures.Today);
        Assert.Equal("Paid", bank.Status);
        Assert.Equal(EventBookingPolicy.Bank, bank.PaymentMethod);
        Assert.Equal("suppliers/1.pdf", bank.ReceiptFilePath);
    }

    // ── Use cases on an in-memory database ──────────────────────────────────

    private SupplierRepository NewRepo(IFileService? files = null) => new(_db, files ?? new FakeFiles());

    private async Task<(WeddingProject Project, SpecItem Line, Supplier Supplier)> SeedAsync()
    {
        _db.Users.Add(TestFixtures.NewUser(ManagerId, "Manager"));
        _db.Users.Add(TestFixtures.NewUser(AccountantId, "Accountant"));
        _db.Halls.Add(TestFixtures.NewHall());
        _db.Slots.Add(TestFixtures.NewSlot());
        var catalogItem = TestFixtures.NewCatalogItem(1, "Hoa tươi", "Decor", "gói", 2_000_000);
        _db.ServiceCatalogItems.Add(catalogItem);
        var project = TestFixtures.NewProject(1, "WPSM-2026-001", customerId: 1, managerId: ManagerId, status: "Locked");
        var line = TestFixtures.NewSpecItem(10, project.ProjectId, catalogItem.ItemId, "Hoa tươi sảnh chính", 1, 2_000_000);
        project.SpecItems.Add(line);
        _db.WeddingProjects.Add(project);
        var supplier = Supplier.Create("Hoa Lan Anh", "0901234567", "Hoa tươi", ManagerId, DateTime.UtcNow);
        _db.Suppliers.Add(supplier);
        await _db.SaveChangesAsync();
        return (project, line, supplier);
    }

    [Fact]
    public async Task Manager_records_a_due_cost_only_for_a_service_line_of_this_event_and_an_active_supplier()
    {
        var (project, line, supplier) = await SeedAsync();
        var repo = NewRepo();
        var useCase = new CreateSupplierPaymentDue(repo, repo, new UnitOfWork(_db));

        var created = await useCase.HandleAsync(project.ProjectCode, ManagerId,
            new SupplierPaymentCommand(supplier.SupplierId, line.SpecItemId, "Đặt cọc hoa", 500_000), default);
        Assert.Equal("Due", created.Status);
        Assert.Equal(line.Description, created.LineLabel);

        await Assert.ThrowsAsync<BusinessRuleException>(() => useCase.HandleAsync(project.ProjectCode, ManagerId,
            new SupplierPaymentCommand(supplier.SupplierId, 999, "Dòng không thuộc sự kiện", 100_000), default));

        supplier.SetStatus("Inactive");
        await _db.SaveChangesAsync();
        await Assert.ThrowsAsync<BusinessRuleException>(() => useCase.HandleAsync(project.ProjectCode, ManagerId,
            new SupplierPaymentCommand(supplier.SupplierId, line.SpecItemId, "Nhà cung cấp đã ngừng", 100_000), default));
    }

    [Fact]
    public async Task Accountant_confirms_cash_directly_and_bank_only_with_a_receipt_then_the_payment_cannot_be_paid_again()
    {
        var (project, line, supplier) = await SeedAsync();
        var repo = NewRepo();
        var uow = new UnitOfWork(_db);
        var createDue = new CreateSupplierPaymentDue(repo, repo, uow);
        var payCash = new PaySupplierPaymentCash(repo, repo, uow);
        var payBank = new PaySupplierPaymentBank(repo, repo, uow);

        var due = await createDue.HandleAsync(project.ProjectCode, ManagerId,
            new SupplierPaymentCommand(supplier.SupplierId, line.SpecItemId, "Đặt cọc hoa", 500_000), default);
        var paid = await payCash.HandleAsync(project.ProjectCode, AccountantId, due.Id, default);
        Assert.NotNull(paid);
        Assert.Equal("Paid", paid!.Status);
        Assert.Equal(EventBookingPolicy.Cash, paid.PaymentMethod);
        await Assert.ThrowsAsync<BusinessRuleException>(() => payCash.HandleAsync(project.ProjectCode, AccountantId, due.Id, default));

        var bankDue = await createDue.HandleAsync(project.ProjectCode, ManagerId,
            new SupplierPaymentCommand(supplier.SupplierId, line.SpecItemId, "In thiếp mời", 1_000_000), default);
        var bankPaid = await payBank.HandleAsync(project.ProjectCode, AccountantId, bankDue.Id, [1, 2, 3], "bien-nhan.pdf", default);
        Assert.NotNull(bankPaid);
        Assert.Equal(EventBookingPolicy.Bank, bankPaid!.PaymentMethod);
        Assert.NotNull(bankPaid.ReceiptFileName);
    }

    [Fact]
    public async Task Expected_profit_is_revenue_minus_supplier_cost_split_into_paid_and_due()
    {
        var (project, line, supplier) = await SeedAsync();
        var repo = NewRepo();
        var uow = new UnitOfWork(_db);
        var createDue = new CreateSupplierPaymentDue(repo, repo, uow);
        var payCash = new PaySupplierPaymentCash(repo, repo, uow);

        var paid = await createDue.HandleAsync(project.ProjectCode, ManagerId,
            new SupplierPaymentCommand(supplier.SupplierId, line.SpecItemId, "Đặt cọc hoa", 500_000), default);
        await payCash.HandleAsync(project.ProjectCode, AccountantId, paid.Id, default);
        await createDue.HandleAsync(project.ProjectCode, ManagerId,
            new SupplierPaymentCommand(supplier.SupplierId, line.SpecItemId, "In thiếp mời", 300_000), default);

        var profit = await repo.GetProfitAsync(project.ProjectCode, default);
        Assert.NotNull(profit);
        Assert.Equal(project.CurrentTotal, profit!.ContractValue);
        Assert.Equal(0m, profit.ConfirmedAddonTotal);
        Assert.Equal(500_000m, profit.SupplierCostPaid);
        Assert.Equal(300_000m, profit.SupplierCostDue);
        Assert.Equal(800_000m, profit.SupplierCostTotal);
        Assert.Equal(profit.Revenue - 800_000m, profit.ExpectedProfit);
    }

    private sealed class FakeFiles : IFileService
    {
        private int _stored;
        public Task<StoredFileView> StoreAsync(int projectId, string purpose, string originalName, byte[] content, int? uploadedBy, CancellationToken ct = default)
        {
            _stored++;
            return Task.FromResult(new StoredFileView(Guid.NewGuid(), purpose, originalName, "application/pdf", content.Length, DateTime.UtcNow)
                { StorageKey = $"test/supplier-payments/{_stored}.pdf" });
        }
        public Task<StoredFileView?> UploadAsync(FileUploadCommand command, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<SignedFileUrl?> GetSignedUrlAsync(Guid fileId, int userId, string? role, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<FileContent?> OpenSignedAsync(Guid fileId, long expires, string signature, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<StoredFileView> StoreForDraftAsync(int contractDraftId, string purpose, string originalName, byte[] content, int? uploadedBy, CancellationToken ct = default) =>
            throw new NotSupportedException();
        public Task<StoredFileView> StoreForPaymentIssueAsync(int paymentIssueId, string purpose, string originalName, byte[] content, int? uploadedBy, CancellationToken ct = default) =>
            throw new NotSupportedException();
        public Task<FileContent?> OpenAsync(string storageKey, string contentType, string fileName, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<byte[]?> ReadAsync(string storageKey, CancellationToken ct = default) => throw new NotSupportedException();
    }
}

using Infrastructure.Email;
using Infrastructure.UseCases;
using Domain.Rules;
using Application.UseCases.Settlement;
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Application.Persistence;
using Domain.Services;
using Infrastructure.Files;
using Infrastructure.Pdf;
using Infrastructure.Persistence;
using Domain.Entities;
using Infrastructure.Persistence.Repositories;
using Xunit;

namespace Tests;

public sealed class ManagerPaymentRepositoryTests : IDisposable
{
    private readonly WpsmDbContext _db;
    private readonly User _customer;
    private readonly User _manager;
    private readonly User _otherManager;
    private readonly WeddingProject _project;

    public ManagerPaymentRepositoryTests()
    {
        _db = TestFixtures.NewDb();

        var hall = new Hall { HallId = 1, Name = "Sanh Diamond", Status = "Active" };
        var slot = new Slot { SlotId = 1, HallId = 1, SlotName = "Toi" };
        _customer = new User { UserId = 11, Email = "cust11@wpsm.local", FullName = "Khach Hang 11", Role = "Customer", Status = "Active", PasswordHash = "x", CreatedAt = DateTime.UtcNow };
        _manager = new User { UserId = 22, Email = "mgr22@wpsm.local", FullName = "Manager 22", Role = "Manager", Status = "Active", PasswordHash = "x", CreatedAt = DateTime.UtcNow };
        _otherManager = new User { UserId = 33, Email = "mgr33@wpsm.local", FullName = "Manager 33", Role = "Manager", Status = "Active", PasswordHash = "x", CreatedAt = DateTime.UtcNow };

        _project = new WeddingProject
        {
            ProjectId = 100,
            ProjectCode = "WPSM-M13-TEST",
            CustomerId = _customer.UserId,
            ManagerId = _manager.UserId,
            HallId = hall.HallId,
            SlotId = slot.SlotId,
            EventDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(40)),
            BaseContractValue = 200_000_000m,
            DepositAmount = 40_000_000m,
            CurrentTotal = 210_000_000m,
            Status = "Locked",
            CreatedAt = DateTime.UtcNow
        };

        _db.Halls.Add(hall);
        _db.Slots.Add(slot);
        _db.Users.AddRange(_customer, _manager, _otherManager,
            new User { UserId = AccountantId, Email = "kt44@wpsm.local", FullName = "Kế toán 44", Role = "Accountant", Status = "Active", PasswordHash = "x", CreatedAt = DateTime.UtcNow });
        _db.WeddingProjects.Add(_project);

        // NRD Payment: 40M, Paid
        _db.Payments.Add(new Payment
        {
            PaymentId = 1,
            ProjectId = _project.ProjectId,
            PaymentType = "Deposit",
            Status = "Paid",
            Amount = 40_000_000m,
            DueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-60)),
            PaidDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-60)),
            PaymentMethod = "Cash",
            RecordedBy = _manager.UserId
        });

        // Confirmed addon contract: 10M.
        var addon = new AddonContract { AddonId = 1, AddonCode = "PS-1", ProjectId = _project.ProjectId, Title = "Thêm âm thanh ánh sáng", Status = "Confirmed",
            CreatedBy = _manager.UserId, CreatedAt = DateTime.UtcNow, ConfirmedAt = DateTime.UtcNow };
        addon.Items.Add(new AddonContractItem { Description = "Âm thanh bổ sung", Quantity = 1, UnitPrice = 10_000_000m });
        _db.AddonContracts.Add(addon);

        _db.SaveChanges();
    }

    public void Dispose() => _db.Dispose();

    private FileService Files() => new(_db, new TestFileStorage(), new FileStorageOptions { RootPath = ".", SigningKey = "test" });
    private ManagerPaymentRepository Repo() => new(_db, Files());
    private const int AccountantId = 44;
    private readonly TestFixtures.RecordingEmailOutbox _outbox = new();

    /// <summary>The real store, except the payment code serial (a PostgreSQL sequence, not in InMemory).</summary>
    private sealed class TestSettlementRequestStore(WpsmDbContext db, Application.Persistence.IFileService files) : ISettlementRequestStore
    {
        private readonly SettlementRequestStore _inner = new(db, files);
        private static long _serial = 500;
        public Task<WeddingProject?> GetEventAsync(string projectCode, CancellationToken ct = default) => _inner.GetEventAsync(projectCode, ct);
        public Task<bool> HasActiveRequestAsync(int projectId, CancellationToken ct = default) => _inner.HasActiveRequestAsync(projectId, ct);
        public Task<PaymentRequest?> GetRequestAsync(int requestId, CancellationToken ct = default) => _inner.GetRequestAsync(requestId, ct);
        public Task<long> NextPaymentSerialAsync(CancellationToken ct = default) => Task.FromResult(Interlocked.Increment(ref _serial));
        public Task<string> GetPaymentCodePrefixAsync(CancellationToken ct = default) => _inner.GetPaymentCodePrefixAsync(ct);
        public Task<string> GetUserNameAsync(int userId, CancellationToken ct = default) => _inner.GetUserNameAsync(userId, ct);
        public Task<StoredFileView> StoreEvidenceAsync(int projectId, UploadedFile file, int uploadedBy, CancellationToken ct = default) => _inner.StoreEvidenceAsync(projectId, file, uploadedBy, ct);
        public void Add(PaymentRequest request) => _inner.Add(request);
        public void Add(PaymentEvidence evidence) => _inner.Add(evidence);
    }

    private sealed class NullNotifier : Application.UseCases.Payments.IPaymentNotifier
    {
        public Task PaymentChangedAsync(Application.UseCases.Payments.PaymentChange change, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class SystemActor : Infrastructure.Auditing.IAuditActor
    {
        public int? UserId => null;
        public string? Name => null;
        public string? Email => null;
        public string? Role => null;
        public string? IpAddress => null;
    }

    private TestSettlementRequestStore RequestStore() => new(_db, Files());
    private SettlementStore Store() => new(_db, Files());
    private SettlementMessages Messages() => new(_db, _outbox, new EmailOptions());
    private PaymentLogWriter Log() => new(_db, new SystemActor());
    private EventMessages Events() => new(_db, _outbox, new EmailOptions());
    private Task<string?> ReportDone(int managerId) =>
        new ReportOperationsDone(RequestStore(), Store(), Messages(), Log(), new NullNotifier(), new UnitOfWork(_db)).HandleAsync(_project.ProjectCode, managerId, "Xong hết");
    private Task<string?> Approve(int id) =>
        new ApproveSettlementRequest(RequestStore(), Store(), new PaymentAccountStore(_db), Messages(), Log(), new NullNotifier(), new UnitOfWork(_db)).HandleAsync(id, AccountantId);
    private Task<bool> Return(int id, string? reason) =>
        new ReturnSettlementRequest(RequestStore(), Messages(), Log(), new NullNotifier(), new UnitOfWork(_db)).HandleAsync(id, reason, AccountantId);
    private Task<bool> Cash(int id, decimal amount) =>
        new CollectSettlementCash(RequestStore(), Store(), new SettlementDocuments(_db, Files()), Events(), Messages(), Log(), new NullNotifier(), new UnitOfWork(_db))
            .HandleAsync(id, new CollectSettlementCashCommand(amount, "Thu tại quầy", null), AccountantId);
    private PaymentRequest Request() => _db.PaymentRequests.Single(r => r.Kind == "Settlement" && r.Status != "Cancelled");
    private void ReceivingAccount()
    {
        _db.PaymentAccounts.Add(new PaymentAccount { PaymentAccountId = 1, BankBin = "970422", BankName = "MBBank", AccountNumber = "0123456789",
            AccountHolder = "CONG TY TIEC CUOI", IsActive = true, CreatedBy = AccountantId, CreatedAt = DateTime.UtcNow });
        _db.SaveChanges();
    }

    private void EventHeld()
    {
        _project.EventDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2));
        _project.Status = "Completed";
        _db.SaveChanges();
    }

    private static RecordPaymentCommand Settlement(decimal amount, string method = "Cash", int dayOffset = 0, byte[]? receipt = null) =>
        new("Settlement", amount, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(dayOffset)), method, receipt,
            receipt is null ? null : "receipt.pdf", receipt is null ? null : "application/pdf");

    [Fact]
    public async Task GetProjectPaymentsAsync_ShowsDepositAndSettlementOnly()
    {
        var overview = await Repo().GetProjectPaymentsAsync(_project.ProjectCode, _manager.UserId, "Manager");

        Assert.NotNull(overview);
        Assert.Equal(210_000_000m, overview.Summary.BaseContractValue);   // contract after adjustments
        Assert.Equal(10_000_000m, overview.Summary.ConfirmedAddonTotal);
        Assert.Equal(220_000_000m, overview.Summary.CurrentProjectTotal);
        Assert.Equal(40_000_000m, overview.Summary.TotalAmountPaid);
        Assert.Equal(180_000_000m, overview.Summary.OutstandingBalance);
        Assert.Equal(2, overview.Milestones.Count);
        Assert.Contains(overview.Milestones, m => m.PaymentType == "Deposit" && m.Status == "Paid");
        var settlement = overview.Milestones.Single(m => m.PaymentType == "Settlement");
        Assert.Equal(180_000_000m, settlement.Amount);
        Assert.Equal("Upcoming", settlement.Status);
    }

    [Fact]
    public async Task GetProjectPaymentsAsync_ForbiddenForUnassignedManager()
    {
        Assert.Null(await Repo().GetProjectPaymentsAsync(_project.ProjectCode, _otherManager.UserId, "Manager"));
    }

    [Fact]
    public async Task ReportDone_RefusedBeforeTheEventDay()
    {
        var message = (await Assert.ThrowsAsync<BusinessRuleException>(() => ReportDone(_manager.UserId))).Message;
        Assert.Contains("ngày tổ chức", message);
    }

    [Fact]
    public async Task ReportDone_OnlyTheManagerInCharge()
    {
        EventHeld();
        var message = (await Assert.ThrowsAsync<BusinessRuleException>(() => ReportDone(_otherManager.UserId))).Message;
        Assert.Contains("quản lý phụ trách", message);
    }

    [Fact]
    public async Task ReportDone_DraftsTheRequestForTheRemainderAndTellsTheAccountants()
    {
        EventHeld();
        var code = await ReportDone(_manager.UserId);

        var request = Request();
        Assert.Equal(code, request.Code);
        Assert.Matches("^MSKTT[0-9]{8}[A-Z0-9]{4}$", request.Code);
        Assert.Equal("Draft", request.Status);
        Assert.Equal(180_000_000m, request.Amount);   // 210M contract + 10M addon - 40M deposit
        Assert.Contains(_db.Notifications, n => n.RecipientId == AccountantId && n.Message.Contains(request.Code));
        Assert.Contains(_db.PaymentLogs, l => l.Action == "ApprovalRequested" && l.PaymentRequestId == request.PaymentRequestId);
        var twice = (await Assert.ThrowsAsync<BusinessRuleException>(() => ReportDone(_manager.UserId))).Message;
        Assert.Contains("đã báo điều hành xong", twice);
    }

    [Fact]
    public async Task ReportDone_RefusedWhileAnAddonIsStillWaitingForTheCustomer()
    {
        _db.AddonContracts.Add(new AddonContract
        {
            AddonId = 2, AddonCode = "PS-2", ProjectId = _project.ProjectId, Title = "Thêm bàn", Status = "PendingCustomer",
            CreatedBy = _manager.UserId, CreatedAt = DateTime.UtcNow
        });
        _db.SaveChanges();
        EventHeld();

        var message = (await Assert.ThrowsAsync<BusinessRuleException>(() => ReportDone(_manager.UserId))).Message;

        Assert.Contains("phát sinh chưa được khách xác nhận", message);
        Assert.Empty(_db.PaymentRequests);
    }

    [Fact]
    public async Task ReportDone_OpensTheSettlementRequestAndFreezesTheAddonsOfTheEvent()
    {
        EventHeld();
        await ReportDone(_manager.UserId);

        var project = await new ProjectRepository(_db, new ProjectReadModel(_db)).GetProjectAsync(_project.ProjectCode);

        Assert.True(project!.HasOpenSettlementRequest);
        Assert.False(project.CanAddAddon);
        Assert.True(await new AddonContractStore(_db).HasOpenSettlementRequestAsync(_project.ProjectId));
    }

    [Fact]
    public async Task Return_NeedsAReason_ThenTheManagerReportsAgain()
    {
        EventHeld();
        await ReportDone(_manager.UserId);
        var id = Request().PaymentRequestId;
        await Assert.ThrowsAsync<BusinessRuleException>(() => Return(id, "x"));

        Assert.True(await Return(id, "Thiếu hợp đồng phát sinh bàn thêm"));

        var returned = _db.PaymentRequests.Single(r => r.PaymentRequestId == id);
        Assert.Equal("Cancelled", returned.Status);
        Assert.Contains("Thiếu hợp đồng phát sinh", returned.CancelReason);
        Assert.Contains(_db.Notifications, n => n.RecipientId == _manager.UserId && n.Message.Contains("trả lại"));
        Assert.NotNull(await ReportDone(_manager.UserId));
    }

    [Fact]
    public async Task Approve_NeedsTheReceivingAccount_ThenSendsTheRequestWithItsInvoice()
    {
        EventHeld();
        await ReportDone(_manager.UserId);
        var id = Request().PaymentRequestId;
        var noAccount = (await Assert.ThrowsAsync<BusinessRuleException>(() => Approve(id))).Message;
        Assert.Contains("tài khoản nhận tiền", noAccount);
        ReceivingAccount();

        await Approve(id);

        var request = Request();
        Assert.Equal("Issued", request.Status);
        Assert.Equal("0123456789", request.AccountNumber);
        Assert.Equal(AccountantId, request.ApprovedBy);
        Assert.Equal("Issued", _db.SettlementInvoices.Single(i => i.ProjectId == _project.ProjectId).Status);
        Assert.Equal("Due", _db.Payments.Single(p => p.PaymentType == "Settlement").Status);
        Assert.Contains(_db.Notifications, n => n.RecipientId == _customer.UserId && n.Message.Contains(request.Code));
        Assert.Contains(_outbox.Messages, m => m.To == _customer.Email && m.Subject.Contains(_project.ProjectCode) && m.Kind == "PaymentRequest");
    }

    [Fact]
    public async Task Cash_OnlyForASentRequest_TheExactAmount_ClosesTheEvent()
    {
        EventHeld();
        ReceivingAccount();
        await ReportDone(_manager.UserId);
        var id = Request().PaymentRequestId;
        Assert.Contains("chưa được duyệt", (await Assert.ThrowsAsync<BusinessRuleException>(() => Cash(id, 180_000_000m))).Message);
        await Approve(id);
        Assert.Contains("180.000.000", (await Assert.ThrowsAsync<BusinessRuleException>(() => Cash(id, 100_000_000m))).Message.Replace(",", "."));

        Assert.True(await Cash(id, 180_000_000m));

        Assert.Equal("Settled", _project.Status);
        var payment = _db.Payments.Single(p => p.PaymentType == "Settlement");
        Assert.Equal("Paid", payment.Status);
        Assert.Equal("Cash", payment.PaymentMethod);
        Assert.Equal(AccountantId, payment.RecordedBy);
        Assert.NotNull(payment.ReceiptFilePath);
        Assert.Equal("Paid", _db.SettlementInvoices.Single(i => i.ProjectId == _project.ProjectId).Status);
        Assert.Equal("Paid", _db.PaymentRequests.Single(r => r.PaymentRequestId == id).Status);
        Assert.Contains(_db.Notifications, n => n.RecipientId == _manager.UserId && n.Message.Contains("đã tất toán"));
    }

    [Fact]
    public async Task PaidByTransfer_StoresTheReceiptBeforeTheRowIsPaid()
    {
        EventHeld();
        ReceivingAccount();
        await ReportDone(_manager.UserId);
        var id = Request().PaymentRequestId;
        await Approve(id);
        // What MatchBankTransaction does when SePay reports the exact amount for the code.
        var request = Request();
        request.Status = "Paid"; request.PaidMethod = "Bank"; request.ReceivedAmount = request.Amount; request.PaidAt = DateTime.UtcNow; request.BankVerification = "Verified";
        _db.SaveChanges();

        await new CompletePaidSettlement(RequestStore(), Store(), new SettlementDocuments(_db, Files()), Events(), Messages(), Log(), new NullNotifier(), new UnitOfWork(_db))
            .HandleAsync(id);

        var payment = _db.Payments.Single(p => p.PaymentType == "Settlement");
        Assert.Equal("Paid", payment.Status);
        Assert.Equal("Bank", payment.PaymentMethod);
        Assert.NotNull(payment.ReceiptFilePath);   // CK_Payment_Paid: a transfer needs its receipt (the settlement receipt PDF)
        Assert.Equal("Settled", _project.Status);
    }

    [Fact]
    public void ReceiptPdfGenerator_GeneratesValidPdfBytes()
    {
        var model = new FinalSettlementReceiptPdfModel(
            ReceiptNumber: "BN-001", ProjectCode: "WPSM-TEST", CoupleName: "Nguyen Van A & Tran Thi B", CustomerEmail: "customer@test.vn",
            CustomerPhone: "0901234567", EventDate: new DateOnly(2026, 12, 1), HallName: "Sanh Diamond", BaseContractValue: 210_000_000m,
            ConfirmedAddonTotal: 10_000_000m, CurrentProjectTotal: 220_000_000m, TotalAmountPaid: 220_000_000m, FinalBalance: 0m,
            Status: "Settled", IssuingManagerName: "Manager Name", IssueDate: DateTime.UtcNow,
            Payments: new (string Type, DateOnly? Date, string? Method, decimal Amount, string? RecordedBy)[]
            {
                ("Tiền đặt cọc", (DateOnly?)new DateOnly(2026, 9, 1), "Cash", 40_000_000m, "Manager"),
                ("Tất toán", (DateOnly?)new DateOnly(2026, 12, 2), "Cash", 180_000_000m, "Manager")
            });

        var pdfBytes = ReceiptPdfGenerator.GenerateFinalSettlementReceiptPdf(model);
        var text = Encoding.ASCII.GetString(pdfBytes);

        Assert.StartsWith("%PDF-1.4", text);
        Assert.Contains("%%EOF", text);
        Assert.Contains("BN-001", text);
        Assert.Contains("Hop dong phat sinh da xac nhan", text);
        Assert.Contains("[Tien dat coc]", text);
        Assert.Contains("[Tat toan]", text);
        Assert.DoesNotContain("?", text);
        Assert.True(SettlementReceiptPdf.IsLegacyAsciiReceipt(pdfBytes));
    }

    [Fact]
    public void SettlementReceiptPdf_Render_GeneratesUnicodePdfWithoutLegacyMarker()
    {
        var model = new FinalSettlementReceiptPdfModel(
            ReceiptNumber: "BN-002", ProjectCode: "WPSM-TEST-VI", CoupleName: "Nguyễn Văn A & Trần Thị B", CustomerEmail: "customer@test.vn",
            CustomerPhone: "0901234567", EventDate: new DateOnly(2026, 12, 28), HallName: "Sảnh Kim Cương", BaseContractValue: 171_400_000m,
            ConfirmedAddonTotal: 0m, CurrentProjectTotal: 171_400_000m, TotalAmountPaid: 171_400_000m, FinalBalance: 0m,
            Status: "Settled", IssuingManagerName: "Minh Quản Lý", IssueDate: DateTime.UtcNow,
            Payments: new (string Type, DateOnly? Date, string? Method, decimal Amount, string? RecordedBy)[]
            {
                ("Tiền đặt cọc", (DateOnly?)new DateOnly(2026, 11, 30), "Cash", 52_000_000m, "Minh Manager"),
                ("Tất toán", (DateOnly?)new DateOnly(2026, 11, 30), "Bank", 119_400_000m, "Minh Manager")
            });

        var pdfBytes = SettlementReceiptPdf.Render(model);
        var header = Encoding.ASCII.GetString(pdfBytes, 0, 8);

        Assert.StartsWith("%PDF-", header);
        Assert.True(pdfBytes.Length > 1000);
        Assert.False(SettlementReceiptPdf.IsLegacyAsciiReceipt(pdfBytes));
    }

    [Fact]
    public async Task GetSettlementReceiptFile_RegeneratesLegacyAsciiStoredPdf()
    {
        _project.Status = "Settled";
        _db.Payments.Add(new Payment
        {
            ProjectId = _project.ProjectId, PaymentType = "Settlement", Amount = 180_000_000m,
            Status = "Paid", PaymentMethod = "Bank", PaidDate = new DateOnly(2026, 12, 2),
            ReceiptFilePath = "legacy/receipt.pdf", RecordedBy = _manager.UserId
        });
        _db.SaveChanges();

        var legacyModel = new FinalSettlementReceiptPdfModel(
            "BN-LEG", _project.ProjectCode, "Nguyễn Văn A & Trần Thị B", "c@test.vn", "0901234567",
            _project.EventDate, "Sảnh Diamond", 210_000_000m, 0m, 210_000_000m, 210_000_000m, 0m,
            "Settled", _manager.FullName, DateTime.UtcNow,
            [("Tiền đặt cọc", _project.EventDate, "Cash", 30_000_000m, _manager.FullName),
             ("Tất toán", _project.EventDate, "Bank", 180_000_000m, _manager.FullName)]);
        var legacyBytes = ReceiptPdfGenerator.GenerateFinalSettlementReceiptPdf(legacyModel);
        await Files().StoreAsync(_project.ProjectId, "SettlementReceipt", $"Bien_nhan_tat_toan_{_project.ProjectCode}.pdf", legacyBytes, _manager.UserId);

        var file = await Repo().GetSettlementReceiptFileAsync(_project.ProjectCode, _manager.UserId, "Manager");

        Assert.NotNull(file);
        Assert.False(SettlementReceiptPdf.IsLegacyAsciiReceipt(file!.Content));
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(file.Content, 0, 8));
    }
}

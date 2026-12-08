using Application.Persistence;
using Application.UseCases.Accounts;
using Application.UseCases.Payments;
using Domain.Entities;
using Domain.Rules;
using Infrastructure.Auditing;
using Infrastructure.Email;
using Infrastructure.Identity;
using Infrastructure.Persistence;
using Infrastructure.Persistence.Repositories;
using Infrastructure.UseCases;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Tests;

/// <summary>Four roles (Admin, Accountant, Manager, Customer): account rules, the first Admin from configuration, and the receiving bank account.</summary>
public sealed class AccountRoleTests
{
    private const int SuperId = 3;
    private const int AccountantId = 4;
    private const int ManagerId = 2;
    private readonly WpsmDbContext _db = TestFixtures.NewDb();
    private readonly TestFixtures.RecordingEmailOutbox _outbox = new();
    private readonly PasswordService _passwords = new(new PasswordHasher<User>());

    private sealed class FixedActor(int? id, string name, string role) : IAuditActor
    {
        public int? UserId => id;
        public string? Name => name;
        public string? Email => null;
        public string? Role => role;
        public string? IpAddress => "203.0.113.7";
    }

    private async Task SeedAsync(bool withAdmin = true)
    {
        _db.Users.AddRange(TestFixtures.NewUser(SuperId, withAdmin ? "Admin" : "Accountant", "super@test.local", "Admin Hòa"),
            TestFixtures.NewUser(AccountantId, "Accountant", "ketoan@test.local", "Kế toán Lan"),
            TestFixtures.NewUser(ManagerId, "Manager", "manager@test.local", "Quản lý Minh"));
        _db.UserSessions.Add(new UserSession { SessionId = Guid.NewGuid(), UserId = AccountantId, CreatedAt = DateTime.UtcNow, LastSeenAt = DateTime.UtcNow, AbsoluteExpiresAt = DateTime.UtcNow.AddHours(8) });
        await _db.SaveChangesAsync();
    }

    private UpdateAccount Update() => new(new AccountStore(_db), new UserAccountRepository(_db), new UnitOfWork(_db));
    private SetAccountStatus Status() => new(new AccountStore(_db), new UserAccountRepository(_db), new UnitOfWork(_db));

    [Fact]
    public void Staff_roles_are_admin_accountant_and_manager()
    {
        Assert.Equal("Admin", AccountPolicy.ParseStaffRole(" Admin "));
        Assert.Equal("Accountant", AccountPolicy.ParseStaffRole("Accountant"));
        Assert.Equal("Manager", AccountPolicy.ParseStaffRole("Manager"));
        Assert.Throws<BusinessRuleException>(() => AccountPolicy.ParseStaffRole("Customer"));
        Assert.Throws<BusinessRuleException>(() => AccountPolicy.ParseStaffRole("SuperAdmin"));
        Assert.Throws<BusinessRuleException>(() => AccountPolicy.EnsureCanChangeRole("Admin", "Accountant", isSelf: false, openEvents: 0, otherActiveAdmins: 0));
        Assert.Throws<BusinessRuleException>(() => AccountPolicy.EnsureCanChangeRole("Accountant", "Admin", isSelf: true, openEvents: 0));
        AccountPolicy.EnsureCanChangeRole("Accountant", "Admin", isSelf: false, openEvents: 0);
        Assert.Throws<BusinessRuleException>(() => AccountPolicy.EnsureCanLock("Admin", isSelf: false, openEvents: 0, otherActiveAdmins: 0));
        AccountPolicy.EnsureCanLock("Accountant", isSelf: false, openEvents: 0, otherActiveAdmins: 0);
    }

    [Fact]
    public async Task An_accountant_account_is_created_with_its_role()
    {
        await SeedAsync();
        var create = new CreateStaffAccount(new AccountStore(_db), _passwords, new AccountMessages(_outbox, new EmailOptions { PublicBaseUrl = "http://test.local" }),
            new UserAccountRepository(_db), new UnitOfWork(_db));

        var created = await create.HandleAsync(new UserAccountCommand("Kế toán Hai", "ketoan2@test.vn", null, "Accountant"));

        Assert.Equal("Accountant", created.Account.Role);
        Assert.False(string.IsNullOrEmpty(created.TemporaryPassword));
    }

    [Fact]
    public async Task Promoting_signs_the_account_out_and_the_last_admin_can_be_neither_demoted_nor_locked()
    {
        await SeedAsync();

        // Promote the accountant: rights changed, so every session of the account ends.
        var promoted = await Update().HandleAsync(AccountantId, new UserAccountCommand("Kế toán Lan", "ketoan@test.local", null, "Admin"), SuperId);
        Assert.Equal("Admin", promoted!.Role);
        Assert.All(_db.UserSessions.Where(s => s.UserId == AccountantId), s => Assert.NotNull(s.RevokedAt));

        // Two Admins: one may move the other back to accountant.
        var demoted = await Update().HandleAsync(AccountantId, new UserAccountCommand("Kế toán Lan", "ketoan@test.local", null, "Accountant"), SuperId);
        Assert.Equal("Accountant", demoted!.Role);

        // Only one left: nobody can demote or lock it, and it cannot change itself.
        await Assert.ThrowsAsync<BusinessRuleException>(() => Update().HandleAsync(SuperId, new UserAccountCommand("Admin Hòa", "super@test.local", null, "Accountant"), SuperId));
        await Assert.ThrowsAsync<BusinessRuleException>(() => Status().HandleAsync(SuperId, false, AccountantId));
        Assert.Equal("Admin", _db.Users.Single(u => u.UserId == SuperId).Role);
    }

    [Fact]
    public async Task The_first_admin_comes_from_configuration_only_while_none_exists()
    {
        await SeedAsync(withAdmin: false);

        await AdminBootstrap.EnsureAsync(_db, "manager@test.local", NullLogger.Instance);
        Assert.DoesNotContain(_db.Users, u => u.Role == "Admin");

        await AdminBootstrap.EnsureAsync(_db, " ketoan@test.local ", NullLogger.Instance);
        Assert.Equal("Admin", _db.Users.Single(u => u.UserId == AccountantId).Role);

        // One exists now: the setting promotes nobody else.
        await AdminBootstrap.EnsureAsync(_db, "super@test.local", NullLogger.Instance);
        Assert.Equal("Accountant", _db.Users.Single(u => u.UserId == SuperId).Role);
    }

    [Fact]
    public async Task Changing_the_receiving_account_retires_the_old_one_logs_both_and_emails_every_admin()
    {
        await SeedAsync();
        var actor = new FixedActor(SuperId, "Admin Hòa", "Admin");
        // No SePay token configured: saved without the SePay check (SepayTests covers the check).
        var use = new SetPaymentAccount(new PaymentAccountStore(_db), new PaymentLogWriter(_db, actor), new PaymentMessages(_db, _outbox, actor),
            SepayTests.Settings(_db), new SepayTests.FakeSepay(), new UnitOfWork(_db));

        await use.HandleAsync(new PaymentAccountCommand("970422", "0123 456 789", "Công ty TNHH Tiệc cưới Đông Á"), SuperId);
        await use.HandleAsync(new PaymentAccountCommand("970436", "1017588888", "CONG TY TNHH TIEC CUOI DONG A"), SuperId);

        var accounts = _db.PaymentAccounts.OrderBy(a => a.PaymentAccountId).ToList();
        Assert.Equal(2, accounts.Count);
        Assert.False(accounts[0].IsActive);
        Assert.Equal("0123456789", accounts[0].AccountNumber);
        Assert.Equal("CONG TY TNHH TIEC CUOI DONG A", accounts[0].AccountHolder);
        Assert.True(accounts[1].IsActive);
        Assert.Equal("Vietcombank", accounts[1].BankName);

        var logs = _db.PaymentLogs.OrderBy(l => l.PaymentLogId).ToList();
        Assert.Equal(2, logs.Count);
        Assert.All(logs, l => Assert.Equal(PaymentLogActions.BankAccountChanged, l.Action));
        Assert.Contains("MB Bank · ****6789 → Vietcombank · ****8888", logs[1].Message);
        Assert.Contains("\"accountNumber\":\"0123456789\"", logs[1].Detail);
        Assert.Equal("203.0.113.7", logs[1].IpAddress);
        Assert.Equal("Admin", logs[1].ActorRole);
        Assert.Equal(2, _outbox.Messages.Count(m => m.To == "super@test.local"));

        await Assert.ThrowsAsync<BusinessRuleException>(() => use.HandleAsync(new PaymentAccountCommand("970436", "1017588888", "Cong ty TNHH Tiec cuoi Dong A"), SuperId));
        await Assert.ThrowsAsync<BusinessRuleException>(() => use.HandleAsync(new PaymentAccountCommand("123456", "1017588888", "A B"), SuperId));
        await Assert.ThrowsAsync<BusinessRuleException>(() => use.HandleAsync(new PaymentAccountCommand("970436", "10-17", "A B"), SuperId));
    }
}

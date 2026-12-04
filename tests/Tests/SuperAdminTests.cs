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

/// <summary>Super Admin (an Admin account with a flag): account rules, the first one from configuration, and the receiving bank account.</summary>
public sealed class SuperAdminTests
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

    private async Task SeedAsync(bool superAdmin = true)
    {
        var super = TestFixtures.NewUser(SuperId, "Admin", "super@test.local", "Super Admin Hòa");
        super.IsSuperAdmin = superAdmin;
        _db.Users.AddRange(super,
            TestFixtures.NewUser(AccountantId, "Admin", "ketoan@test.local", "Kế toán Lan"),
            TestFixtures.NewUser(ManagerId, "Manager", "manager@test.local", "Quản lý Minh"));
        _db.UserSessions.Add(new UserSession { SessionId = Guid.NewGuid(), UserId = AccountantId, CreatedAt = DateTime.UtcNow, LastSeenAt = DateTime.UtcNow, AbsoluteExpiresAt = DateTime.UtcNow.AddHours(8) });
        await _db.SaveChangesAsync();
    }

    private UpdateAccount Update() => new(new AccountStore(_db), new UserAccountRepository(_db), new UnitOfWork(_db));
    private SetAccountStatus Status() => new(new AccountStore(_db), new UserAccountRepository(_db), new UnitOfWork(_db));

    [Fact]
    public void Role_options_split_into_stored_role_and_flag()
    {
        Assert.Equal(("Admin", true), AccountPolicy.ParseStaffRole("SuperAdmin"));
        Assert.Equal(("Admin", false), AccountPolicy.ParseStaffRole(" Admin "));
        Assert.Equal(("Manager", false), AccountPolicy.ParseStaffRole("Manager"));
        Assert.Throws<BusinessRuleException>(() => AccountPolicy.ParseStaffRole("Customer"));
        Assert.Equal("SuperAdmin", AccountPolicy.RoleOption("Admin", true));
        Assert.Equal("Manager", AccountPolicy.RoleOption("Manager", true));
        Assert.Throws<BusinessRuleException>(() => AccountPolicy.EnsureCanChangeSuperAdmin(true, false, isSelf: false, otherActiveSuperAdmins: 0));
        Assert.Throws<BusinessRuleException>(() => AccountPolicy.EnsureCanChangeSuperAdmin(false, true, isSelf: true, otherActiveSuperAdmins: 3));
        AccountPolicy.EnsureCanChangeSuperAdmin(true, false, isSelf: false, otherActiveSuperAdmins: 1);
        Assert.Throws<BusinessRuleException>(() => new User { Role = "Manager" }.SetSuperAdmin(true));
    }

    [Fact]
    public async Task A_super_admin_account_is_created_and_shown_with_its_role_option()
    {
        await SeedAsync();
        var create = new CreateStaffAccount(new AccountStore(_db), _passwords, new AccountMessages(_outbox, new EmailOptions { PublicBaseUrl = "http://test.local" }),
            new UserAccountRepository(_db), new UnitOfWork(_db));

        var created = await create.HandleAsync(new UserAccountCommand("Super Hai", "super2@test.vn", null, "SuperAdmin"));

        Assert.Equal("Admin", created.Account.Role);
        Assert.True(created.Account.IsSuperAdmin);
        Assert.Equal("SuperAdmin", created.Account.RoleOption);
    }

    [Fact]
    public async Task Granting_super_admin_signs_the_account_out_and_the_last_one_can_be_neither_demoted_nor_locked()
    {
        await SeedAsync();

        // Promote the accountant: rights changed, so every session of the account ends.
        var promoted = await Update().HandleAsync(AccountantId, new UserAccountCommand("Kế toán Lan", "ketoan@test.local", null, "SuperAdmin"), SuperId);
        Assert.True(promoted!.IsSuperAdmin);
        Assert.All(_db.UserSessions.Where(s => s.UserId == AccountantId), s => Assert.NotNull(s.RevokedAt));

        // Two Super Admins: one may demote the other back to accountant.
        var demoted = await Update().HandleAsync(AccountantId, new UserAccountCommand("Kế toán Lan", "ketoan@test.local", null, "Admin"), SuperId);
        Assert.False(demoted!.IsSuperAdmin);

        // Only one left: nobody can remove or lock it, and it cannot change itself.
        await Assert.ThrowsAsync<BusinessRuleException>(() => Update().HandleAsync(SuperId, new UserAccountCommand("Super Admin Hòa", "super@test.local", null, "Admin"), SuperId));
        await Assert.ThrowsAsync<BusinessRuleException>(() => Status().HandleAsync(SuperId, false, AccountantId));
        Assert.True(_db.Users.Single(u => u.UserId == SuperId).IsSuperAdmin);
    }

    [Fact]
    public async Task Making_a_super_admin_a_manager_drops_the_flag()
    {
        await SeedAsync();
        await Update().HandleAsync(AccountantId, new UserAccountCommand("Kế toán Lan", "ketoan@test.local", null, "SuperAdmin"), SuperId);

        var manager = await Update().HandleAsync(AccountantId, new UserAccountCommand("Kế toán Lan", "ketoan@test.local", null, "Manager"), SuperId);

        Assert.Equal("Manager", manager!.Role);
        Assert.False(manager.IsSuperAdmin);
    }

    [Fact]
    public async Task The_first_super_admin_comes_from_configuration_only_while_none_exists()
    {
        await SeedAsync(superAdmin: false);

        await SuperAdminBootstrap.EnsureAsync(_db, "manager@test.local", NullLogger.Instance);
        Assert.DoesNotContain(_db.Users, u => u.IsSuperAdmin);

        await SuperAdminBootstrap.EnsureAsync(_db, " ketoan@test.local ", NullLogger.Instance);
        Assert.True(_db.Users.Single(u => u.UserId == AccountantId).IsSuperAdmin);

        // One exists now: the setting promotes nobody else.
        await SuperAdminBootstrap.EnsureAsync(_db, "super@test.local", NullLogger.Instance);
        Assert.False(_db.Users.Single(u => u.UserId == SuperId).IsSuperAdmin);
    }

    [Fact]
    public async Task Changing_the_receiving_account_retires_the_old_one_logs_both_and_emails_every_super_admin()
    {
        await SeedAsync();
        var actor = new FixedActor(SuperId, "Super Admin Hòa", "SuperAdmin");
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
        Assert.Equal("SuperAdmin", logs[1].ActorRole);
        Assert.Equal(2, _outbox.Messages.Count(m => m.To == "super@test.local"));

        await Assert.ThrowsAsync<BusinessRuleException>(() => use.HandleAsync(new PaymentAccountCommand("970436", "1017588888", "Cong ty TNHH Tiec cuoi Dong A"), SuperId));
        await Assert.ThrowsAsync<BusinessRuleException>(() => use.HandleAsync(new PaymentAccountCommand("123456", "1017588888", "A B"), SuperId));
        await Assert.ThrowsAsync<BusinessRuleException>(() => use.HandleAsync(new PaymentAccountCommand("970436", "10-17", "A B"), SuperId));
    }
}

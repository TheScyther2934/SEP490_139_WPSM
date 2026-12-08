using Application.Persistence;
using Application.UseCases.Payments;
using Domain.Rules;
using Infrastructure.Auditing;
using Infrastructure.Payments;
using Infrastructure.Persistence;
using Infrastructure.UseCases;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Tests;

/// <summary>SePay connection: encrypted secrets, screen value over .env, token tried before saving, receiving account must be watched by SePay.</summary>
public sealed class SepayTests
{
    private const int SuperId = 3;
    private static readonly string Key = Convert.ToBase64String(Enumerable.Range(1, 32).Select(i => (byte)i).ToArray());
    private const string GoodToken = "TOKENAAAA1111BBBB2222CCCC3333DDDD";
    private readonly WpsmDbContext _db = TestFixtures.NewDb();
    private readonly TestFixtures.RecordingEmailOutbox _outbox = new();

    public sealed class FakeSepay : ISepayClient
    {
        public List<SepayLinkedAccount> Accounts { get; } = [];
        public bool Down { get; set; }
        public int Calls { get; private set; }
        public Task<IReadOnlyList<SepayLinkedAccount>> GetLinkedAccountsAsync(string apiToken, CancellationToken cancellationToken = default)
        {
            Calls++;
            if (Down) throw new SepayUnavailableException("down");
            if (apiToken != GoodToken) throw new SepayUnavailableException("rejected", tokenRejected: true);
            return Task.FromResult<IReadOnlyList<SepayLinkedAccount>>(Accounts);
        }

        public List<SepayTransaction> Transactions { get; } = [];
        public Task<IReadOnlyList<SepayTransaction>> GetTransactionsAsync(string apiToken, string accountNumber, DateTime sinceUtc, CancellationToken cancellationToken = default)
        {
            Calls++;
            if (Down) throw new SepayUnavailableException("down");
            return Task.FromResult<IReadOnlyList<SepayTransaction>>(Transactions.Where(t => t.AccountNumber == accountNumber).ToList());
        }
    }

    private sealed class Actor : IAuditActor
    {
        public int? UserId => SuperId;
        public string? Name => "Super Admin Hòa";
        public string? Email => null;
        public string? Role => "Admin";
        public string? IpAddress => "203.0.113.7";
    }

    private static IConfiguration Config(string? key = null, string? envToken = null) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Payments:SecretsKey"] = key,
            ["Sepay:ApiToken"] = envToken
        }).Build();

    /// <summary>Settings store with the given master key and .env token (none by default).</summary>
    public static SepaySettingsStore Settings(WpsmDbContext db, string? key = null, string? envToken = null)
    {
        var config = Config(key, envToken);
        return new SepaySettingsStore(db, new AesGcmSecretProtector(config), config);
    }

    private async Task SeedAsync()
    {
        var super = TestFixtures.NewUser(SuperId, "Admin", "super@test.local", "Super Admin Hòa");
        _db.Users.Add(super);
        await _db.SaveChangesAsync();
    }

    private SetSepayConnection Connect(FakeSepay sepay, string? key = "use-default") =>
        new(Settings(_db, key == "use-default" ? Key : key), new AesGcmSecretProtector(Config(key == "use-default" ? Key : key)), sepay,
            new PaymentLogWriter(_db, new Actor()), new PaymentMessages(_db, _outbox, new Actor()), new UnitOfWork(_db));

    private SetPaymentAccount Account(FakeSepay sepay, string? envToken = null) =>
        new(new PaymentAccountStore(_db), new PaymentLogWriter(_db, new Actor()), new PaymentMessages(_db, _outbox, new Actor()),
            Settings(_db, Key, envToken), sepay, new UnitOfWork(_db));

    [Fact]
    public void Secrets_round_trip_only_with_the_same_master_key()
    {
        var protector = new AesGcmSecretProtector(Config(Key));
        var cipher = protector.Protect(GoodToken);

        Assert.StartsWith("v1:", cipher);
        Assert.DoesNotContain(GoodToken, cipher);
        Assert.NotEqual(cipher, protector.Protect(GoodToken)); // random nonce
        Assert.Equal(GoodToken, protector.Unprotect(cipher));
        Assert.Null(new AesGcmSecretProtector(Config(Convert.ToBase64String(new byte[32]))).Unprotect(cipher));
        Assert.False(new AesGcmSecretProtector(Config()).IsReady);
        Assert.False(new AesGcmSecretProtector(Config("too-short")).IsReady);
        Assert.Equal("TOKE••••3333", SepayPolicy.Mask("TOKEN-ABC-3333"));
    }

    [Fact]
    public async Task A_new_token_is_tried_first_then_stored_encrypted_logged_masked_and_emailed()
    {
        await SeedAsync();
        var sepay = new FakeSepay();
        sepay.Accounts.Add(new SepayLinkedAccount("970422", "MBBank", "0123453888", "NGUYEN QUOC CUONG", true, "Cuong"));

        await Assert.ThrowsAsync<BusinessRuleException>(() => Connect(sepay).HandleAsync(new SepayConnectionCommand("WRONGTOKEN1111222233334444", null), SuperId));
        await Assert.ThrowsAsync<BusinessRuleException>(() => Connect(sepay, key: null).HandleAsync(new SepayConnectionCommand(GoodToken, null), SuperId));
        await Assert.ThrowsAsync<BusinessRuleException>(() => Connect(sepay).HandleAsync(new SepayConnectionCommand(" ", " "), SuperId));
        Assert.Empty(_db.SystemSettings.Where(s => s.SettingKey.StartsWith("Sepay.")));

        var accounts = await Connect(sepay).HandleAsync(new SepayConnectionCommand(GoodToken, "whsec-12345678"), SuperId);

        Assert.Single(accounts);
        var stored = _db.SystemSettings.Single(s => s.SettingKey == SepaySettingsStore.TokenKey);
        Assert.DoesNotContain(GoodToken, stored.SettingValue);
        var credentials = await Settings(_db, Key).GetAsync();
        Assert.Equal(GoodToken, credentials.ApiToken);
        Assert.Equal("whsec-12345678", credentials.WebhookSecret);
        Assert.Equal("Screen", credentials.TokenSource);
        var log = _db.PaymentLogs.Single(l => l.Action == PaymentLogActions.SepayConnectionChanged);
        Assert.DoesNotContain(GoodToken, log.Message + log.Detail);
        Assert.Contains("TOKE••••DDDD", log.Message);
        Assert.Contains(_outbox.Messages, m => m.To == "super@test.local" && m.Subject.Contains("SePay"));
    }

    [Fact]
    public async Task The_screen_value_wins_over_env_and_an_unreadable_value_is_flagged()
    {
        await SeedAsync();
        Assert.Equal("Env", (await Settings(_db, Key, envToken: "ENVTOKEN").GetAsync()).TokenSource);
        Assert.Equal("None", (await Settings(_db, Key).GetAsync()).TokenSource);

        await Connect(new FakeSepay()).HandleAsync(new SepayConnectionCommand(GoodToken, null), SuperId);
        Assert.Equal(GoodToken, (await Settings(_db, Key, envToken: "ENVTOKEN").GetAsync()).ApiToken);

        // Another API of the team with a different master key cannot read it: it falls back to .env and says so.
        var other = await Settings(_db, Convert.ToBase64String(new byte[32]), envToken: "ENVTOKEN").GetAsync();
        Assert.Equal("ENVTOKEN", other.ApiToken);
        Assert.True(other.StoredButUnreadable);
    }

    [Fact]
    public async Task With_a_token_only_an_account_sepay_watches_is_saved_and_its_holder_comes_from_sepay()
    {
        await SeedAsync();
        await Connect(new FakeSepay()).HandleAsync(new SepayConnectionCommand(GoodToken, null), SuperId);
        var sepay = new FakeSepay();
        sepay.Accounts.Add(new SepayLinkedAccount("970422", "MBBank", "0123453888", "NGUYEN QUOC CUONG", true, "Cuong"));
        sepay.Accounts.Add(new SepayLinkedAccount("970436", "Vietcombank", "999888777", "CONG TY A", false, null));

        await Assert.ThrowsAsync<BusinessRuleException>(() => Account(sepay).HandleAsync(new PaymentAccountCommand("970422", "0123450000", "AI DO"), SuperId));
        await Assert.ThrowsAsync<BusinessRuleException>(() => Account(sepay).HandleAsync(new PaymentAccountCommand("970436", "0123453888", "AI DO"), SuperId));
        await Assert.ThrowsAsync<BusinessRuleException>(() => Account(sepay).HandleAsync(new PaymentAccountCommand("970436", "999888777", "CONG TY A"), SuperId));
        sepay.Down = true;
        await Assert.ThrowsAsync<BusinessRuleException>(() => Account(sepay).HandleAsync(new PaymentAccountCommand("970422", "0123453888", "AI DO"), SuperId));
        Assert.Empty(_db.PaymentAccounts);

        sepay.Down = false;
        await Account(sepay).HandleAsync(new PaymentAccountCommand("970422", "0123453888", "Gõ sai tên"), SuperId);

        var saved = _db.PaymentAccounts.Single();
        Assert.Equal("NGUYEN QUOC CUONG", saved.AccountHolder);
        Assert.NotNull(saved.ProviderVerifiedAt);
        Assert.Contains("đã đối chiếu SePay", _db.PaymentLogs.Single(l => l.Action == PaymentLogActions.BankAccountChanged).Message);
    }

    [Fact]
    public async Task Without_a_token_the_account_is_saved_unverified_and_the_log_says_so()
    {
        await SeedAsync();
        var sepay = new FakeSepay();

        await Account(sepay).HandleAsync(new PaymentAccountCommand("970422", "0123453888", "Nguyen Quoc Cuong"), SuperId);

        Assert.Equal(0, sepay.Calls);
        Assert.Null(_db.PaymentAccounts.Single().ProviderVerifiedAt);
        Assert.Contains("chưa đối chiếu SePay", _db.PaymentLogs.Single().Message);
    }

    [Fact]
    public async Task An_account_saved_before_the_token_is_verified_in_place_and_its_holder_corrected()
    {
        await SeedAsync();
        var sepay = new FakeSepay();
        sepay.Accounts.Add(new SepayLinkedAccount("970422", "MBBank", "0123453888", "NGUYEN QUOC CUONG", true, "Cuong"));
        await Account(sepay).HandleAsync(new PaymentAccountCommand("970422", "0123453888", "Nguyen Q Cuong"), SuperId); // no token yet
        var verify = () => new VerifyPaymentAccount(new PaymentAccountStore(_db), Settings(_db, Key), sepay, new PaymentLogWriter(_db, new Actor()), new UnitOfWork(_db)).HandleAsync();

        await Assert.ThrowsAsync<BusinessRuleException>(verify); // not connected yet
        await Assert.ThrowsAsync<BusinessRuleException>(() => Account(sepay).HandleAsync(new PaymentAccountCommand("970422", "0123453888", "NGUYEN Q CUONG"), SuperId));

        await Connect(new FakeSepay()).HandleAsync(new SepayConnectionCommand(GoodToken, null), SuperId);
        await verify();

        var account = _db.PaymentAccounts.Single();
        Assert.Equal("NGUYEN QUOC CUONG", account.AccountHolder);
        Assert.NotNull(account.ProviderVerifiedAt);
        var log = _db.PaymentLogs.Single(l => l.Action == PaymentLogActions.BankAccountVerified);
        Assert.Contains("NGUYEN Q CUONG → NGUYEN QUOC CUONG", log.Message);

        sepay.Accounts.Clear(); // unlinked on SePay since: refused, still one account
        await Assert.ThrowsAsync<BusinessRuleException>(verify);
        Assert.Single(_db.PaymentAccounts);
    }
}

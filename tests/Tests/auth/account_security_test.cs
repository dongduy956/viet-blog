using Auth.Application.Interfaces;
using Auth.Application.Services;
using Auth.Domain.Entities;
using Auth.Domain.Interfaces;
using Auth.Infrastructure.Persistence;
using Contracts.Common;
using Contracts.Events;
using Contracts.Protos.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace Tests;

/// <summary>Password attempts, two-step sign-in, sign-in with Google, e-mail confirmation and deleting an account.</summary>
[Collection("api")]
public sealed class account_security_test(host_auth host)
{
    private const string Password = "right-password";

    [Fact]
    public async Task password_attempts_are_limited_even_for_an_account_that_does_not_exist()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var auth = scope.ServiceProvider.GetRequiredService<IAuthService>();
        var user = await AddUserAsync(scope);

        foreach (var name in new[] { user.Username, $"nobody_{Guid.NewGuid():N}" })
        {
            for (var attempt = 0; attempt < 10; attempt++)
                Assert.Equal("invalid_credentials", (await auth.LoginAsync(Credential(name, "wrong"))).Errors.Single().Code);
            Assert.Equal(CredentialGuard.TooManyAttemptsCode, (await auth.LoginAsync(Credential(name, "wrong"))).Errors.Single().Code);
        }
        // Not with the right password either, and not with the other name of the same account.
        Assert.Equal(429, (await auth.LoginAsync(Credential(user.Email, Password))).Errors.Single().StatusCode);

        await scope.ServiceProvider.GetRequiredService<CredentialGuard>().ForgetPasswordAttemptsAsync(user.Id);
        (await auth.LoginAsync(Credential(user.Username, Password))).ShouldSucceed();
    }

    [Fact]
    public async Task right_password_starts_the_count_again()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var auth = scope.ServiceProvider.GetRequiredService<IAuthService>();
        var user = await AddUserAsync(scope);

        for (var round = 0; round < 2; round++)
        {
            for (var attempt = 0; attempt < 9; attempt++) await auth.LoginAsync(Credential(user.Username, "wrong"));
            (await auth.LoginAsync(Credential(user.Username, Password))).ShouldSucceed();
        }
        var redis = scope.ServiceProvider.GetRequiredService<IConnectionMultiplexer>().GetDatabase();
        await auth.LoginAsync(Credential(user.Username, "wrong"));
        Assert.InRange((await redis.KeyTimeToLiveAsync($"auth:attempts:password:{user.Id}"))!.Value.TotalMinutes, 14, 15);
    }

    [Fact]
    public async Task changing_the_password_ends_the_other_sessions()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var auth = scope.ServiceProvider.GetRequiredService<IAuthService>();
        var account = scope.ServiceProvider.GetRequiredService<IAccountSecurityService>();
        var user = await AddUserAsync(scope);
        var other = (await auth.LoginAsync(Credential(user.Username, Password))).ShouldSucceed();

        var wrong = await account.ChangePasswordAsync(
            new PasswordChange { CurrentPassword = "wrong", NewPassword = "another-password" }, user.Id);
        Assert.Equal(400, wrong.Errors.Single().StatusCode);
        Assert.Equal("weak_password", (await account.ChangePasswordAsync(
            new PasswordChange { CurrentPassword = Password, NewPassword = "short" }, user.Id)).Errors.Single().Code);

        var session = (await account.ChangePasswordAsync(
            new PasswordChange { CurrentPassword = Password, NewPassword = "another-password" }, user.Id)).ShouldSucceed();

        Assert.False((await auth.RefreshAsync(new TokenRefresh { RefreshToken = other.RefreshToken })).IsSuccess);
        (await auth.RefreshAsync(new TokenRefresh { RefreshToken = session.RefreshToken })).ShouldSucceed();
        Assert.False((await auth.LoginAsync(Credential(user.Username, Password))).IsSuccess);
        (await auth.LoginAsync(Credential(user.Username, "another-password"))).ShouldSucceed();
    }

    [Fact]
    public async Task two_step_sign_in_asks_for_a_code_that_works_once()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var auth = scope.ServiceProvider.GetRequiredService<IAuthService>();
        var account = scope.ServiceProvider.GetRequiredService<IAccountSecurityService>();
        var user = await AddUserAsync(scope);

        Assert.False((await account.BeginTwoFactorAsync(new PasswordProof { Password = "wrong" }, user.Id)).IsSuccess);
        var setup = (await account.BeginTwoFactorAsync(new PasswordProof { Password = Password }, user.Id)).ShouldSucceed();
        Assert.Contains($"secret={setup.Secret}", setup.Uri);
        // Nothing is asked for until the app has shown that it works.
        Assert.NotEmpty((await auth.LoginAsync(Credential(user.Username, Password))).ShouldSucceed().AccessToken);

        var step = Totp.StepAt(DateTime.UtcNow);
        Assert.False((await account.EnableTwoFactorAsync(new TwoFactorCode { Code = WrongCode(setup.Secret, step) }, user.Id)).IsSuccess);
        // The code of the last step, so that the current one is still free for signing in.
        var recovery = (await account.EnableTwoFactorAsync(
            new TwoFactorCode { Code = Totp.CodeAt(setup.Secret, step - 1) }, user.Id)).ShouldSucceed().Codes;
        Assert.Equal(10, recovery.Distinct().Count());
        scope.ServiceProvider.GetRequiredService<AuthDbContext>().ChangeTracker.Clear();

        var first = (await auth.LoginAsync(Credential(user.Username, Password))).ShouldSucceed();
        Assert.Empty(first.AccessToken);
        Assert.Empty(first.RefreshToken);
        Assert.False((await auth.LoginAsync(Ticket(first, WrongCode(setup.Secret, step)))).IsSuccess);
        var code = Totp.CodeAt(setup.Secret, step);
        Assert.NotEmpty((await auth.LoginAsync(Ticket(first, code))).ShouldSucceed().AccessToken);
        Assert.Equal("two_factor_ticket_expired", (await auth.LoginAsync(Ticket(first, code))).Errors.Single().Code);

        var second = (await auth.LoginAsync(Credential(user.Username, Password))).ShouldSucceed();
        Assert.Equal("invalid_two_factor_code", (await auth.LoginAsync(Ticket(second, code))).Errors.Single().Code);
        (await auth.LoginAsync(Ticket(second, recovery[0].ToLowerInvariant()))).ShouldSucceed();
        var third = (await auth.LoginAsync(Credential(user.Username, Password))).ShouldSucceed();
        Assert.False((await auth.LoginAsync(Ticket(third, recovery[0]))).IsSuccess);
        var status = (await account.GetTwoFactorAsync(user.Id)).ShouldSucceed();
        Assert.True(status.Enabled);
        Assert.Equal(9, status.RecoveryCodesLeft);

        (await account.DisableTwoFactorAsync(new PasswordProof { Password = Password }, user.Id)).ShouldSucceed();
        Assert.NotEmpty((await auth.LoginAsync(Credential(user.Username, Password))).ShouldSucceed().AccessToken);
    }

    [Fact]
    public async Task authenticator_codes_are_limited()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var account = scope.ServiceProvider.GetRequiredService<IAccountSecurityService>();
        var user = await AddUserAsync(scope);
        var setup = (await account.BeginTwoFactorAsync(new PasswordProof { Password = Password }, user.Id)).ShouldSucceed();
        var wrong = new TwoFactorCode { Code = WrongCode(setup.Secret, Totp.StepAt(DateTime.UtcNow)) };
        for (var attempt = 0; attempt < 10; attempt++) await account.EnableTwoFactorAsync(wrong, user.Id);
        Assert.Equal(429, (await account.EnableTwoFactorAsync(wrong, user.Id)).Errors.Single().StatusCode);
    }

    // Test vectors of RFC 6238 for SHA-1, with the last six of the eight digits.
    [Theory]
    [InlineData(59, "287082")]
    [InlineData(1111111109, "081804")]
    [InlineData(1234567890, "005924")]
    [InlineData(20000000000, "353130")]
    public void totp_follows_the_standard(long seconds, string code)
    {
        const string secret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";
        var time = DateTime.UnixEpoch.AddSeconds(seconds);
        Assert.Equal(code, Totp.CodeAt(secret, Totp.StepAt(time)));
        Assert.Equal(Totp.StepAt(time), Totp.FindStep(secret, code, time.AddSeconds(30)));
        Assert.Null(Totp.FindStep(secret, code, time.AddSeconds(90)));
        Assert.Matches("^[A-Z2-7]{32}$", Totp.NewSecret());
    }

    [Fact]
    public async Task registration_sends_a_link_that_confirms_only_that_address()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var mail = new RecordingMail();
        var confirmations = ActivatorUtilities.CreateInstance<EmailConfirmationSender>(scope.ServiceProvider, mail);
        var auth = ActivatorUtilities.CreateInstance<AuthService>(scope.ServiceProvider, confirmations);
        var account = scope.ServiceProvider.GetRequiredService<IAccountSecurityService>();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var name = $"confirm_{Guid.NewGuid().ToString("N")[..10]}";

        var registered = (await auth.RegisterAsync(new Registration
        {
            Email = $"{name}@example.com", Username = name, DisplayName = name, Password = Password
        })).ShouldSucceed();
        var token = ((ConfirmEmailMailData)Assert.Single(mail.Events).Data).ConfirmUrl.Split("token=")[1];
        var user = await db.Users.SingleAsync(item => item.Id == registered.UserId);
        Assert.False(user.IsEmailConfirmed);

        user.Email = $"{name}-new@example.com";
        await db.SaveChangesAsync();
        Assert.False((await account.ConfirmEmailAsync(new EmailConfirmation { Token = token })).IsSuccess);
        user.Email = $"{name}@example.com";
        await db.SaveChangesAsync();
        Assert.False((await account.ConfirmEmailAsync(new EmailConfirmation { Token = "nonsense" })).IsSuccess);
        (await account.ConfirmEmailAsync(new EmailConfirmation { Token = token })).ShouldSucceed();
        (await account.ConfirmEmailAsync(new EmailConfirmation { Token = token })).ShouldSucceed();
        Assert.True(user.IsEmailConfirmed);

        // A new address has to be confirmed again.
        var users = ActivatorUtilities.CreateInstance<UserService>(scope.ServiceProvider, confirmations);
        (await users.UpdateCurrentAsync(new CurrentUserUpdate { Email = $"{name}-2@example.com" }, user.Id)).ShouldSucceed();
        Assert.False(user.IsEmailConfirmed);
        Assert.Equal($"{name}-2@example.com", mail.Events[^1].RecipientEmail);
    }

    [Fact]
    public async Task google_creates_an_account_and_finds_it_again_by_its_subject()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var subject = Guid.NewGuid().ToString("N");
        var google = new FakeGoogle { Identity = new GoogleIdentity(subject, $"{subject[..12]}@gmail.test", "Google Person") };
        var auth = ActivatorUtilities.CreateInstance<AuthService>(scope.ServiceProvider, google);
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();

        Assert.NotEmpty((await auth.LoginWithGoogleAsync(new GoogleCredential { IdToken = "x" })).ShouldSucceed().AccessToken);
        var user = await db.Users.SingleAsync(item => item.Email == google.Identity.Email);
        Assert.True(user.IsEmailConfirmed);
        Assert.Equal("Google Person", user.DisplayName);

        google.Identity = google.Identity with { Email = $"other-{subject[..12]}@gmail.test" };
        (await auth.LoginWithGoogleAsync(new GoogleCredential { IdToken = "x" })).ShouldSucceed();
        Assert.Equal(1, await db.ExternalLogins.CountAsync(item => item.Subject == subject && item.UserId == user.Id));
        Assert.False(await db.Users.AnyAsync(item => item.Email == google.Identity.Email));

        user.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Equal("account_disabled", (await auth.LoginWithGoogleAsync(new GoogleCredential { IdToken = "x" })).Errors.Single().Code);
        google.Identity = null;
        Assert.Equal("invalid_google_token", (await auth.LoginWithGoogleAsync(new GoogleCredential { IdToken = "x" })).Errors.Single().Code);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task google_links_an_account_with_the_same_address(bool confirmed)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var user = await AddUserAsync(scope, confirmed);
        var google = new FakeGoogle { Identity = new GoogleIdentity(Guid.NewGuid().ToString("N"), user.Email, "Owner") };
        var auth = ActivatorUtilities.CreateInstance<AuthService>(scope.ServiceProvider, google);
        var before = (await auth.LoginAsync(Credential(user.Username, Password))).ShouldSucceed();

        (await auth.LoginWithGoogleAsync(new GoogleCredential { IdToken = "x" })).ShouldSucceed();

        // Whoever registered with an address that is not theirs must not stay in the account of its owner.
        Assert.Equal(confirmed, (await auth.LoginAsync(Credential(user.Username, Password))).IsSuccess);
        Assert.Equal(confirmed, (await auth.RefreshAsync(new TokenRefresh { RefreshToken = before.RefreshToken })).IsSuccess);
    }

    [Fact]
    public async Task deleting_an_account_leaves_nothing_about_the_person()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var cleaner = new FakeCleaner { Fails = true };
        var account = ActivatorUtilities.CreateInstance<AccountSecurityService>(scope.ServiceProvider, cleaner);
        var auth = scope.ServiceProvider.GetRequiredService<IAuthService>();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var user = await AddUserAsync(scope);
        var (name, email) = (user.Username, user.Email);
        var session = (await auth.LoginAsync(Credential(name, Password))).ShouldSucceed();

        Assert.False((await account.DeleteAccountAsync(new PasswordProof { Password = "wrong" }, user.Id)).IsSuccess);
        Assert.Equal(503, (await account.DeleteAccountAsync(new PasswordProof { Password = Password }, user.Id)).Errors.Single().StatusCode);
        Assert.Null(user.DeletedAt);
        cleaner.Fails = false;
        (await account.DeleteAccountAsync(new PasswordProof { Password = Password }, user.Id)).ShouldSucceed();

        db.ChangeTracker.Clear();
        var row = await db.Users.IgnoreQueryFilters().Include(item => item.UserRoles).SingleAsync(item => item.Id == user.Id);
        Assert.NotNull(row.DeletedAt);
        Assert.DoesNotContain(name, $"{row.Email} {row.Username} {row.DisplayName} {row.Bio}");
        Assert.Empty(row.UserRoles);
        Assert.False((await auth.RefreshAsync(new TokenRefresh { RefreshToken = session.RefreshToken })).IsSuccess);
        // The address is free again.
        (await auth.RegisterAsync(new Registration
        {
            Email = email, Username = name, DisplayName = name, Password = Password
        })).ShouldSucceed();
    }

    [Fact]
    public async Task last_administrator_cannot_delete_the_account()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var account = ActivatorUtilities.CreateInstance<AccountSecurityService>(scope.ServiceProvider, new FakeCleaner());
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Roles.Where(role => role.GrantAllPermissions)
            .ExecuteUpdateAsync(update => update.SetProperty(role => role.GrantAllPermissions, false));
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var role = new RoleEntity { Code = $"full-{suffix}", Name = $"Full {suffix}", IsActive = true, GrantAllPermissions = true };
        var user = await AddUserAsync(scope);
        user.UserRoles.Add(new UserRoleEntity { Role = role });
        await db.SaveChangesAsync();

        var result = await account.DeleteAccountAsync(new PasswordProof { Password = Password }, user.Id);

        Assert.Equal("last_administrator", result.Errors.Single().Code);
    }

    private static async Task<UserEntity> AddUserAsync(AsyncServiceScope scope, bool confirmed = true)
    {
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var name = $"safe_{Guid.NewGuid().ToString("N")[..12]}";
        var user = new UserEntity
        {
            Username = name,
            Email = $"{name}@example.com",
            DisplayName = name,
            Bio = $"About {name}",
            PasswordHash = PasswordHasher.Hash(Password),
            IsActive = true,
            IsEmailConfirmed = confirmed,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private static LoginCredential Credential(string name, string password) =>
        new() { Username = name, Password = password, IpAddress = "127.0.0.1" };

    private static LoginCredential Ticket(AuthToken answer, string code) =>
        new() { Mode = "two_factor", TwoFactorTicket = answer.TwoFactorTicket, Code = code };

    private static string WrongCode(string secret, long step)
    {
        var near = Enumerable.Range(-3, 7).Select(offset => Totp.CodeAt(secret, step + offset)).ToHashSet();
        return Enumerable.Range(0, 20).Select(number => number.ToString("D6")).First(code => !near.Contains(code));
    }

    private sealed class FakeGoogle : IGoogleTokenVerifier
    {
        public GoogleIdentity? Identity { get; set; }
        public string ClientId => "client";
        public Task<GoogleIdentity?> VerifyAsync(string idToken, CancellationToken cancellationToken = default) => Task.FromResult(Identity);
    }

    private sealed class FakeCleaner : IAccountDataCleaner
    {
        public bool Fails { get; set; }
        public Task ForgetCallerAsync(CancellationToken cancellationToken = default) =>
            Fails ? Task.FromException(new InvalidOperationException("Post does not answer")) : Task.CompletedTask;
    }

    private sealed class RecordingMail : IMailEventPublisher
    {
        public List<MailEvent> Events { get; } = [];
        public Task PublishAsync(MailEvent mailEvent, CancellationToken cancellationToken = default)
        {
            Events.Add(mailEvent);
            return Task.CompletedTask;
        }
    }
}

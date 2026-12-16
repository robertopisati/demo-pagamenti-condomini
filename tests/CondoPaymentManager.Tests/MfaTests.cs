using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using System.Net.Http.Json;
using CondoPaymentManager.Api;
using CondoPaymentManager.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static CondoPaymentManager.Tests.RestApiTests;

namespace CondoPaymentManager.Tests;

public sealed class MfaTests
{
    private const string Start = "/api/auth/enrollment/start";
    private const string Confirm = "/api/auth/enrollment/confirm";
    private const string Login = "/api/auth/login";
    private static readonly StartRequest Setup = new(Email, TestPassword, EnrollmentCode);

    internal static async Task<RecoveryResponse> EnrollAsync(HttpClient client)
    {
        using var start = await client.PostAsJsonAsync(Start, Setup);
        var enrollment = await start.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<EnrollmentResponse>();
        using var confirmation = await client.PostAsJsonAsync(Confirm,
            new ConfirmRequest(Email, enrollment!.Ticket, TestAuthenticator.Code(enrollment.Key, 0)));
        return (await confirmation.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<RecoveryResponse>())!;
    }

    [SqlServerFact]
    public async Task OnlyOneActivationAndOneLoginPerFactorAcrossServers()
    {
        await using var database = await TestDatabase.CreateAsync();
        using var app = OpenApi(database.ConnectionString, provision: true);
        using var first = CreateHttpsClient(app);
        using var other = OpenApi(database.ConnectionString, provision: true);
        using var second = CreateHttpsClient(other);
        using var denied = await first.PostAsJsonAsync(Start, Setup with { EnrollmentCode = Guid.NewGuid().ToString() });
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        var starts = await Task.WhenAll(first.PostAsJsonAsync(Start, Setup), second.PostAsJsonAsync(Start, Setup));
        var pending = await starts[0].EnsureSuccessStatusCode().Content.ReadFromJsonAsync<EnrollmentResponse>();
        Assert.True(pending!.Key == (await starts[1].EnsureSuccessStatusCode().Content.ReadFromJsonAsync<EnrollmentResponse>())!.Key);
        Assert.All(starts, x => Assert.True(x.Headers.CacheControl?.NoStore));
        Assert.Equal(HttpStatusCode.Unauthorized, (await first.GetAsync("/api/condos")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await first.PostAsync("/hubs/notifications/negotiate", null)).StatusCode);
        var code = TestAuthenticator.Code(pending.Key, 0);
        var confirm = new ConfirmRequest(Email, pending.Ticket, code);
        Assert.Equal(HttpStatusCode.Unauthorized, (await first.PostAsJsonAsync(Confirm, confirm with { Ticket = "invalid" })).StatusCode);
        var activated = await RaceAsync(first, second, Confirm, confirm);
        var codes = (await activated.Content.ReadFromJsonAsync<RecoveryResponse>())!.RecoveryCodes;
        Assert.Equal(10, codes.Distinct().Count());
        Assert.DoesNotContain("accessToken", await activated.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, (await second.PostAsJsonAsync(Start, Setup)).StatusCode);
        await using var db = database.Open();
        var values = await db.UserTokens.Select(x => x.Value!).ToListAsync();
        Assert.Equal(2, values.Count);
        Assert.All(values, value => Assert.False(value.Contains(pending.Key) || codes.Any(value.Contains)));

        using var restarted = OpenApi(database.ConnectionString, provision: true);
        using var third = CreateHttpsClient(restarted);
        var login = new LoginRequest(Email, TestPassword, code.Insert(3, "-"), null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await third.PostAsJsonAsync(Login, login)).StatusCode);
        var next = TestAuthenticator.Code(pending.Key, 1);
        var response = await RaceAsync(second, third, Login, login with { Totp = next.Insert(3, " ") });
        Assert.Equal("Bearer", (await response.Content.ReadFromJsonAsync<AccessTokenResponse>())!.TokenType);
        Assert.Equal(HttpStatusCode.Unauthorized, (await third.PostAsJsonAsync(Login, login with { Totp = next })).StatusCode);
        var recovery = new LoginRequest(Email, TestPassword, null, codes[0]);
        await RaceAsync(second, third, Login, recovery);
        Assert.Equal(HttpStatusCode.Unauthorized, (await third.PostAsJsonAsync(Login, recovery)).StatusCode);

        var records = db.Set<UsedAuthenticatorCode>();
        Assert.Equal(2, await records.CountAsync());
        Assert.All(await records.ToListAsync(), x => Assert.InRange(x.ExpiresAtUtc, DateTime.UtcNow.AddSeconds(120), DateTime.UtcNow.AddSeconds(181)));
        await records.ExecuteUpdateAsync(set => set.SetProperty(x => x.ExpiresAtUtc, DateTime.UtcNow.AddSeconds(-1)));
        // Simulate expiration without waiting or modifying Identity's clock.
        Assert.Equal(HttpStatusCode.OK, (await third.PostAsJsonAsync(Login, login with { Totp = next })).StatusCode);
        Assert.Equal(1, await records.CountAsync());
    }

    [SqlServerFact]
    public async Task ChangedReplayKeyFailsClosedWithoutResettingAuthenticator()
    {
        await using var database = await TestDatabase.CreateAsync();
        using var app = OpenApi(database.ConnectionString, provision: true);
        using var client = CreateHttpsClient(app);
        var recovery = await EnrollAsync(client);
        using var broken = app.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:ReplayKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            })));
        Assert.ThrowsAny<CryptographicException>(() => CreateHttpsClient(broken));
        using var restored = OpenApi(database.ConnectionString, provision: true);
        using var restoredClient = CreateHttpsClient(restored);
        var login = new LoginRequest(Email, TestPassword, null, recovery.RecoveryCodes[0]);
        using var response = await restoredClient.PostAsJsonAsync(Login, login);
        response.EnsureSuccessStatusCode();
    }

    [SqlServerFact]
    public async Task InvalidActivationCannotIssueRecoveryCodesAndBothFactorsAreRejectedTogether()
    {
        await using var database = await TestDatabase.CreateAsync();
        using var app = OpenApi(database.ConnectionString, provision: true);
        using var client = CreateHttpsClient(app);
        using var start = await client.PostAsJsonAsync(Start, Setup);
        var pending = await start.Content.ReadFromJsonAsync<EnrollmentResponse>();
        var confirm = new ConfirmRequest(Email, pending!.Ticket, "12x456");
        using var invalid = await client.PostAsJsonAsync(Confirm, confirm);
        Assert.Equal(HttpStatusCode.Unauthorized, invalid.StatusCode);
        Assert.DoesNotContain("recoveryCodes", await invalid.Content.ReadAsStringAsync());
        var valid = TestAuthenticator.Code(pending.Key, 0);
        var login = new LoginRequest(Email, TestPassword, valid, null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(Login, login)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Login, login with { RecoveryCode = "invalid" })).StatusCode);
        await using var db = database.Open();
        Assert.False((await db.Users.SingleAsync()).TwoFactorEnabled);
        Assert.Empty(await db.Set<UsedAuthenticatorCode>().ToListAsync());
        using var activated = await client.PostAsJsonAsync(Confirm, confirm with { Totp = valid });
        activated.EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(Confirm, confirm)).StatusCode);
    }

    private static async Task<HttpResponseMessage> RaceAsync<T>(HttpClient first, HttpClient second, string path, T body)
    {
        var results = await Task.WhenAll(first.PostAsJsonAsync(path, body), second.PostAsJsonAsync(path, body));
        Assert.Single(results, x => x.StatusCode == HttpStatusCode.Unauthorized);
        return Assert.Single(results, x => x.StatusCode == HttpStatusCode.OK);
    }

    [SqlServerFact]
    public async Task MissingExpiredAndInvalidFactorsCannotIssueTokensOrResetLockout()
    {
        await using var database = await TestDatabase.CreateAsync();
        using var app = OpenApi(database.ConnectionString, provision: true);
        using var client = CreateHttpsClient(app);
        using var start = await client.PostAsJsonAsync(Start, Setup);
        var enrollment = await start.Content.ReadFromJsonAsync<EnrollmentResponse>();
        var confirm = new ConfirmRequest(Email, enrollment!.Ticket, TestAuthenticator.Code(enrollment.Key, 0));
        using var activated = await client.PostAsJsonAsync(Confirm, confirm);
        activated.EnsureSuccessStatusCode();
        var login = new LoginRequest(Email, TestPassword, null, null);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Login, login)).StatusCode);
        var expired = TestAuthenticator.Code(enrollment.Key, -5);
        foreach (var code in new[] { expired, "ABCDEF", "123", "00000+", "1234567" })
        {
            using var failed = await client.PostAsJsonAsync(Login, login with { Totp = code });
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
            Assert.DoesNotContain("accessToken", await failed.Content.ReadAsStringAsync());
        }

        await using var db = database.Open();
        Assert.True((await db.Users.SingleAsync()).LockoutEnd > DateTimeOffset.UtcNow);
        using var locked = await client.PostAsJsonAsync(Login, login with { Totp = TestAuthenticator.Code(enrollment.Key, 1) });
        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);
    }
}

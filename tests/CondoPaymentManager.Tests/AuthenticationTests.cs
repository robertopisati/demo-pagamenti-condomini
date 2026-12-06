using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using CondoPaymentManager.Api;
using CondoPaymentManager.Core;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace CondoPaymentManager.Tests;

public sealed class AuthenticationTests
{
    private const string Issuer = "CondoPaymentManager.Demo";
    private const string Audience = "CondoPaymentManager.Api";
    private const string NoDatabase = "Server=localhost;Database=AuthenticationOnly;Integrated Security=True";

    [Fact]
    public void IssuedTokenContainsOnlyTheExpectedIdentityAndExpiresInFifteenMinutes()
    {
        var clock = TimeProvider.System;
        var issuer = new JwtIssuer(Issuer, Audience, new SymmetricSecurityKey(RestApiTests.TestSigningKey), clock);
        var response = issuer.Issue(DemoUser.AdministratorId);
        var token = new JwtSecurityTokenHandler().ReadJwtToken(response.AccessToken);
        Assert.Equal("Bearer", response.TokenType);
        Assert.Equal(900, response.ExpiresIn);
        Assert.Equal(TimeSpan.FromMinutes(15), token.ValidTo - token.ValidFrom);
        Assert.Equal(DemoUser.AdministratorId.ToString(), token.Subject);
        Assert.False(string.IsNullOrEmpty(token.Id));
        Assert.DoesNotContain(token.Claims, claim => claim.Type is "email" or "password");
    }

    [Theory]
    [InlineData("missing", HttpStatusCode.Unauthorized)]
    [InlineData("expired", HttpStatusCode.Unauthorized)]
    [InlineData("altered", HttpStatusCode.Unauthorized)]
    [InlineData("wrong-key", HttpStatusCode.Unauthorized)]
    [InlineData("wrong-issuer", HttpStatusCode.Unauthorized)]
    [InlineData("wrong-audience", HttpStatusCode.Unauthorized)]
    [InlineData("audience-with-slash", HttpStatusCode.Unauthorized)]
    [InlineData("wrong-algorithm", HttpStatusCode.Unauthorized)]
    [InlineData("bad-subject", HttpStatusCode.Unauthorized)]
    [InlineData("non-administrator", HttpStatusCode.Forbidden)]
    public async Task RejectsInvalidCredentialsAndEnforcesPolicy(string scenario, HttpStatusCode expected)
    {
        using var app = RestApiTests.OpenApi(NoDatabase);
        using var client = RestApiTests.CreateHttpsClient(app);
        if (scenario != "missing")
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken(scenario));
        }

        using var response = await client.GetAsync("/api/condos");

        Assert.Equal(expected, response.StatusCode);
        if (expected == HttpStatusCode.Unauthorized)
        {
            Assert.Contains(response.Headers.WwwAuthenticate, header => header.Scheme == "Bearer");
        }
    }

    [Fact]
    public async Task LoginRejectsHttpBeforeAccessingDatabase()
    {
        using var app = RestApiTests.OpenApi(NoDatabase);
        using var client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { UserName = "demo-admin", Password = RestApiTests.TestPassword });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task RateLimiterRejectsEleventhRequestFromSameIp()
    {
        using var app = RestApiTests.OpenApi(NoDatabase);
        using var client = RestApiTests.CreateHttpsClient(app);
        for (var attempt = 0; attempt < 10; attempt++)
        {
            using var invalid = await client.PostAsJsonAsync("/api/auth/login", new { });
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using var rejected = await client.PostAsJsonAsync("/api/auth/login", new { });
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
    }

    [SqlServerFact]
    public async Task UpgradesM3AndProvisionsOnceWithHashedPassword()
    {
        await using var database = await TestDatabase.CreateAsync("20261205104017_InitialDataLayer");
        await using var context = database.Open();
        await context.Database.MigrateAsync();
        Assert.Equal(2, await context.Invoices.CountAsync());
        Assert.All(await context.Invoices.ToListAsync(), invoice => Assert.Null(invoice.RegisteredByUserId));
        Assert.All(await context.Condos.ToListAsync(), condo => Assert.Equal(DemoUser.AdministratorId, condo.UserId));

        using var first = RestApiTests.OpenApi(database.ConnectionString, provision: true);
        using var firstClient = RestApiTests.CreateHttpsClient(first);
        using var login = await firstClient.PostAsJsonAsync("/api/auth/login",
            new { UserName = "demo-admin", Password = RestApiTests.TestPassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.True(login.Headers.CacheControl?.NoStore);
        var account = await context.Users.AsNoTracking().SingleAsync();
        Assert.Equal(DemoUser.AdministratorId, account.Id);
        Assert.False(string.IsNullOrEmpty(account.PasswordHash));
        Assert.NotEqual(RestApiTests.TestPassword, account.PasswordHash);

        using var second = RestApiTests.OpenApi(database.ConnectionString, provision: true);
        using var secondClient = RestApiTests.CreateHttpsClient(second);
        Assert.Equal(account.PasswordHash, (await context.Users.AsNoTracking().SingleAsync()).PasswordHash);
    }

    [SqlServerFact]
    public async Task DevelopmentLoginUsesPublicPasswordAfterProvisioningOrExplicitReset()
    {
        await using var database = await TestDatabase.CreateAsync();
        using (var app = RestApiTests.OpenApi(database.ConnectionString, useLocalDemoPassword: true))
        using (var client = RestApiTests.CreateHttpsClient(app))
        using (var login = await client.PostAsJsonAsync("/api/auth/login",
            new { UserName = "demo-admin", Password = "amministratore" }))
        {
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        }

        await using var db = database.Open();
        var user = await db.Users.SingleAsync();
        user.PasswordHash = new Microsoft.AspNetCore.Identity.PasswordHasher<Infrastructure.ApplicationUser>()
            .HashPassword(user, RestApiTests.TestPassword);
        await db.SaveChangesAsync();

        using (var app = RestApiTests.OpenApi(database.ConnectionString, useLocalDemoPassword: true))
        using (var client = RestApiTests.CreateHttpsClient(app))
        using (var login = await client.PostAsJsonAsync("/api/auth/login",
            new { UserName = "demo-admin", Password = RestApiTests.TestPassword }))
        {
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        }

        using var reset = RestApiTests.OpenApi(database.ConnectionString, useLocalDemoPassword: true, resetLocalDemoPassword: true);
        using var resetClient = RestApiTests.CreateHttpsClient(reset);
        using var resetLogin = await resetClient.PostAsJsonAsync("/api/auth/login",
            new { UserName = "demo-admin", Password = "amministratore" });
        Assert.Equal(HttpStatusCode.OK, resetLogin.StatusCode);
        Assert.Equal(1, await db.Users.CountAsync());
    }

    [SqlServerFact]
    public async Task FailedLoginsLockAccountAndReturnTheSameErrorAsUnknownUser()
    {
        await using var database = await TestDatabase.CreateAsync();
        using var app = RestApiTests.OpenApi(database.ConnectionString, provision: true);
        using var client = RestApiTests.CreateHttpsClient(app);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var failed = await client.PostAsJsonAsync("/api/auth/login",
                new { UserName = "demo-admin", Password = $"wrong-{Guid.NewGuid():N}" });
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        using var locked = await client.PostAsJsonAsync("/api/auth/login",
            new { UserName = "demo-admin", Password = RestApiTests.TestPassword });
        using var unknown = await client.PostAsJsonAsync("/api/auth/login",
            new { UserName = "unknown", Password = RestApiTests.TestPassword });
        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.True(locked.Headers.CacheControl?.NoStore);
        var lockedProblem = await locked.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>();
        var unknownProblem = await unknown.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>();
        Assert.NotNull(lockedProblem);
        Assert.NotNull(unknownProblem);
        Assert.Equal(lockedProblem.Title, unknownProblem.Title);
        await using var context = database.Open();
        Assert.True((await context.Users.SingleAsync()).LockoutEnd > DateTimeOffset.UtcNow);
    }

    internal static string CreateToken(string scenario, DateTime? expires = null)
    {
        var now = DateTime.UtcNow;
        var subject = scenario switch
        {
            "non-administrator" => Guid.NewGuid().ToString(),
            "bad-subject" => "invalid",
            _ => DemoUser.AdministratorId.ToString(),
        };
        var algorithm = scenario == "wrong-algorithm" ? SecurityAlgorithms.HmacSha384 : SecurityAlgorithms.HmacSha256;
        var key = scenario == "wrong-key"
            ? RandomNumberGenerator.GetBytes(64)
            : RestApiTests.TestSigningKey;
        var handler = new JwtSecurityTokenHandler();
        var token = handler.CreateEncodedJwt(new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, subject)]),
            Issuer = scenario == "wrong-issuer" ? "OtherIssuer" : Issuer,
            Audience = scenario switch
            {
                "wrong-audience" => "OtherAudience",
                "audience-with-slash" => Audience + "/",
                _ => Audience,
            },
            NotBefore = now.AddMinutes(-2),
            Expires = expires ?? (scenario == "expired" ? now.AddMinutes(-1) : now.AddMinutes(1)),
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), algorithm),
        });
        if (scenario == "altered")
        {
            var signatureStart = token.LastIndexOf('.') + 1;
            var changedCharacter = token[signatureStart] == 'A' ? 'B' : 'A';
            token = token[..signatureStart] + changedCharacter + token[(signatureStart + 1)..];
        }

        return token;
    }
}

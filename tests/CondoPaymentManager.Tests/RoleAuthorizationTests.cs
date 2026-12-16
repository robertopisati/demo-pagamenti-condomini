using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CondoPaymentManager.Api;
using CondoPaymentManager.Core;
using CondoPaymentManager.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using static CondoPaymentManager.Tests.RestApiTests;

namespace CondoPaymentManager.Tests;

public sealed class RoleAuthorizationTests
{
    private static async Task<string> EnrollAsync(HttpClient client, string email, string password, string enrollmentCode)
    {
        using var start = await client.PostAsJsonAsync("/api/auth/enrollment/start", new { email, password, enrollmentCode });
        var setup = (await start.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<EnrollmentResponse>())!;
        using var confirm = await client.PostAsJsonAsync("/api/auth/enrollment/confirm",
            new ConfirmRequest(email, setup.Ticket, TestAuthenticator.Code(setup.Key, 0)));
        var recovery = await confirm.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<RecoveryResponse>();
        Assert.Equal(10, recovery!.RecoveryCodes.Distinct().Count());
        return setup.Key;
    }

    private static async Task<string> LoginAsync(HttpClient client, string email, string password, string key,
        Guid id, string role)
    {
        var request = new LoginRequest(email, password, TestAuthenticator.Code(key, 1), null);
        using var login = await client.PostAsJsonAsync("/api/auth/login", request);
        var session = (await login.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<AccessTokenResponse>())!;
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(session.AccessToken);
        Assert.Equal(id.ToString(), jwt.Subject);
        Assert.Equal(role, session.Role);
        Assert.Equal(role, jwt.Payload["role"]);
        Assert.Equal("mfa", jwt.Payload["amr"]);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        using var replay = await client.PostAsJsonAsync("/api/auth/login", request);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        return session.AccessToken;
    }

    [SqlServerFact]
    public async Task UpgradeFromM81PreservesTheEnrolledAdministratorAndPrivatePassword()
    {
        await using var database = await TestDatabase.CreateAsync("20261216141657_AuthenticatorReplay");
        await using var db = database.Open();
        var admin = new ApplicationUser
        {
            Id = DemoUser.AdministratorId, UserName = "demo-admin", NormalizedUserName = "DEMO-ADMIN",
            Email = Email, NormalizedEmail = Email.ToUpperInvariant(), SecurityStamp = Guid.NewGuid().ToString(),
        };
        var password = $"Aa1!{Guid.NewGuid():N}";
        var hash = admin.PasswordHash = new PasswordHasher<ApplicationUser>().HashPassword(admin, password);
        db.Users.Add(admin);
        await db.SaveChangesAsync();

        string key;
        using (var original = OpenApi(database.ConnectionString))
        using (var client = CreateHttpsClient(original))
        {
            key = await EnrollAsync(client, Email, password, EnrollmentCode);
        }

        var tokens = await db.UserTokens.AsNoTracking().OrderBy(t => t.Name).Select(t => t.Value).ToListAsync();
        Assert.NotEmpty(tokens);
        await db.Database.MigrateAsync();
        using var upgraded = OpenApi(database.ConnectionString, provision: true, withApprover: true);
        using var session = CreateHttpsClient(upgraded);
        await LoginAsync(session, Email, password, key, DemoUser.AdministratorId, DemoUser.Administrator);
        Assert.Equal(hash, (await db.Users.AsNoTracking().SingleAsync(u => u.Id == admin.Id)).PasswordHash);
        Assert.Equal(tokens, await db.UserTokens.AsNoTracking().OrderBy(t => t.Name).Select(t => t.Value).ToListAsync());
    }

    [SqlServerFact]
    public async Task BothAccountsSurviveRestartAndReceiveOnlyTheirOwnNotifications()
    {
        await using var database = await TestDatabase.CreateAsync();
        string adminKey, approverKey;
        using (var setup = OpenApi(database.ConnectionString, provision: true, withApprover: true))
        using (var client = CreateHttpsClient(setup))
        {
            adminKey = await EnrollAsync(client, Email, TestPassword, EnrollmentCode);
            approverKey = await EnrollAsync(client, ApproverEmail, ApproverPassword, ApproverCode);
            Assert.NotEqual(adminKey, approverKey);
        }

        using var app = OpenApi(database.ConnectionString, provision: true, withApprover: true);
        using var admin = CreateHttpsClient(app);
        using var approver = CreateHttpsClient(app);
        Assert.Equal(HttpStatusCode.Unauthorized, (await approver.GetAsync("/api/invoice-approvals")).StatusCode);
        var adminToken = await LoginAsync(admin, Email, TestPassword, adminKey, DemoUser.AdministratorId, DemoUser.Administrator);
        var approverToken = await LoginAsync(approver, ApproverEmail, ApproverPassword, approverKey,
            DemoUser.ApproverId, DemoUser.InvoiceApprover);
        await using var db = database.Open();
        Assert.Equal(2, await db.Users.CountAsync(u => u.TwoFactorEnabled));
        Assert.Equal(2, await db.Roles.CountAsync());
        Assert.Equal(2, await db.UserRoles.CountAsync());

        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await using var desktop = NotificationTests.CreateConnection(app, adminToken);
        await using var mobile = NotificationTests.CreateConnection(app, approverToken);
        var adminEvents = NotificationTests.Subscribe(desktop);
        var approverEvents = NotificationTests.Subscribe(mobile);
        await desktop.StartAsync(deadline.Token);
        await mobile.StartAsync(deadline.Token);

        var request = await ReadSeedRequestAsync(admin);
        using var rejected = await admin.PostAsJsonAsync("/api/invoices",
            request with { InvoiceNumber = "UNSIGNED-001", Pdf = TestDocuments.Unsigned });
        var unsigned = (await rejected.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<InvoiceResponse>())!;
        Assert.Equal("SignatureMissing", unsigned.ReasonCode);
        var blocked = $"/api/invoice-approvals/{unsigned.Id}";
        Assert.Empty((await approver.GetFromJsonAsync<PendingInvoice[]>("/api/invoice-approvals"))!);
        Assert.Equal(HttpStatusCode.NotFound, (await approver.GetAsync(blocked)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await approver.GetAsync(blocked + "/document")).StatusCode);
        Assert.Equal(TestDocuments.Unsigned, await admin.GetByteArrayAsync(blocked + "/document"));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"/api/invoices/{unsigned.Id}/approve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await approver.PostAsync(blocked + "/approve", null)).StatusCode);
        Assert.False(await db.Notifications.AnyAsync());
        Assert.False(await db.Payments.AnyAsync());

        using var registration = await admin.PostAsJsonAsync("/api/invoices", request);
        var invoice = (await registration.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<InvoiceResponse>())!;
        var notice = await approverEvents.ReadAsync(deadline.Token);
        Assert.Equal(invoice.Id, notice.InvoiceId);
        Assert.Null(notice.PaymentId);
        Assert.Null(notice.Status);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsync($"/api/notifications/{notice.Id}/read", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await approver.PutAsync($"/api/notifications/{notice.Id}/read", null)).StatusCode);
        var path = $"/api/invoice-approvals/{invoice.Id}";
        Assert.Contains((await approver.GetFromJsonAsync<PendingInvoice[]>("/api/invoice-approvals"))!, x => x.Id == invoice.Id);
        Assert.Equal(TestDocuments.Signed, await approver.GetByteArrayAsync(path + "/document"));
        var detail = await approver.GetFromJsonAsync<PendingInvoice>(path);
        Assert.Equal(invoice.Amount, detail!.Amount);
        Assert.NotEmpty(detail.Condo);
        Assert.NotEmpty(detail.Supplier);

        using var approval = await approver.PostAsync($"{path}/approve", null);
        var receipt = await approval.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(invoice.Id, Assert.Single(receipt.EnumerateObject()).Value.GetGuid());
        var authorized = await adminEvents.ReadAsync(deadline.Token);
        Assert.Equal("Authorized", authorized.Status);
        var payment = await db.Payments.SingleAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await approver.GetAsync(path + "/document")).StatusCode);
        Assert.Equal(payment.Id, authorized.PaymentId);
        Assert.Equal(invoice.Id, payment.InvoiceId);
        Assert.Equal(DemoUser.ApproverId, (await db.PaymentEvents.SingleAsync()).ActorUserId);
        Assert.Equal(payment.Id, (await db.Jobs.SingleAsync()).PaymentId);
        Assert.Equal(HttpStatusCode.NotFound, (await approver.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await approver.PostAsync($"{path}/approve", null)).StatusCode);
        Assert.DoesNotContain((await approver.GetFromJsonAsync<PendingInvoice[]>("/api/invoice-approvals"))!, x => x.Id == invoice.Id);

        foreach (var endpoint in new[] { "condos", "suppliers", "invoices", $"invoices/{invoice.Id}",
                     "payments", $"payments/{payment.Id}", $"payments/{payment.Id}/events" })
            Assert.Equal(HttpStatusCode.Forbidden, (await approver.GetAsync($"/api/{endpoint}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await approver.PostAsJsonAsync("/api/invoices", request)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await approver.PostAsync($"/api/invoices/{invoice.Id}/approve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await approver.PutAsJsonAsync($"/api/invoices/{invoice.Id}", request)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await approver.PutAsync($"/api/notifications/{authorized.Id}/read", null)).StatusCode);
        var history = await approver.GetFromJsonAsync<NotificationPage>("/api/notifications");
        Assert.Equal(notice.Id, Assert.Single(history!.Items).Id);
        Assert.Equal(authorized.Id, Assert.Single((await admin.GetFromJsonAsync<NotificationPage>("/api/notifications"))!.Items).Id);

        // A second registration acts as an ordered barrier for the approver's SignalR stream.
        using var another = await admin.PostAsJsonAsync("/api/invoices", request with { InvoiceNumber = "API-002" });
        var next = await another.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<InvoiceResponse>();
        Assert.Equal(next!.Id, (await approverEvents.ReadAsync(deadline.Token)).InvoiceId);
    }

    [SqlServerFact]
    public async Task DifferentRolesRaceForOneApprovalAndOnlyTheWinnerIsCredited()
    {
        await using var database = await TestDatabase.CreateAsync();
        using var app = OpenApi(database.ConnectionString, new ConcurrentApprovalGate(), provision: true, withApprover: true);
        using var admin = CreateHttpsClient(app);
        using var approver = CreateHttpsClient(app);
        var adminKey = await EnrollAsync(admin, Email, TestPassword, EnrollmentCode);
        var approverKey = await EnrollAsync(approver, ApproverEmail, ApproverPassword, ApproverCode);
        await LoginAsync(admin, Email, TestPassword, adminKey, DemoUser.AdministratorId, DemoUser.Administrator);
        await LoginAsync(approver, ApproverEmail, ApproverPassword, approverKey, DemoUser.ApproverId, DemoUser.InvoiceApprover);
        using var created = await admin.PostAsJsonAsync("/api/invoices", await ReadSeedRequestAsync(admin));
        created.EnsureSuccessStatusCode();
        var invoice = (await approver.GetFromJsonAsync<PendingInvoice[]>("/api/invoice-approvals"))!.First();
        var results = await Task.WhenAll(admin.PostAsync($"/api/invoices/{invoice.Id}/approve", null),
            approver.PostAsync($"/api/invoice-approvals/{invoice.Id}/approve", null));
        Assert.Equal(HttpStatusCode.OK, results[0].StatusCode);
        await using var db = database.Open();
        var actor = (await db.PaymentEvents.SingleAsync()).ActorUserId;
        Assert.True(actor == DemoUser.AdministratorId || actor == DemoUser.ApproverId);
        Assert.Equal(actor == DemoUser.ApproverId ? HttpStatusCode.OK : HttpStatusCode.NotFound, results[1].StatusCode);
        Assert.Equal((await db.Payments.SingleAsync()).Id, (await db.Jobs.SingleAsync()).PaymentId);
        Assert.Equal(DemoUser.AdministratorId, (await db.Notifications.SingleAsync(n => n.PaymentEventId != null)).UserId);
    }
}

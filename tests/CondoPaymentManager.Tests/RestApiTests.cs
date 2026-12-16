using System.Security.Cryptography.X509Certificates;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CondoPaymentManager.Api;
using CondoPaymentManager.Core;
using CondoPaymentManager.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CondoPaymentManager.Tests;

public sealed class RestApiTests
{
    [SqlServerFact]
    public async Task RegistersAndListsInvoiceWithoutAuthorizingPayment()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = OpenApi(database);
        using var client = await SignInAsync(app);
        var request = await ReadSeedRequestAsync(client);

        using var response = await client.PostAsJsonAsync("/api/invoices", new
        {
            request.CondoId, request.SupplierId, request.InvoiceNumber, request.Amount, request.DueDate,
            request.FileName, request.Pdf, RegisteredByUserId = Guid.NewGuid(),
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var invoice = await response.Content.ReadFromJsonAsync<InvoiceResponse>();
        Assert.NotNull(invoice);
        Assert.Equal("API-001", invoice.InvoiceNumber);
        Assert.Equal(request.Amount, invoice.Amount);
        Assert.Equal(DemoUser.AdministratorId, invoice.RegisteredByUserId);
        Assert.Equal(request.DueDate, invoice.DueDate);
        Assert.Equal(TimeSpan.Zero, invoice.CreatedAt.Offset);
        Assert.Equal($"/api/invoices/{invoice.Id}", response.Headers.Location?.OriginalString);
        Assert.Equal(invoice, await client.GetFromJsonAsync<InvoiceResponse>(response.Headers.Location));
        Assert.Contains(invoice, (await client.GetFromJsonAsync<InvoiceResponse[]>("/api/invoices"))!);
        Assert.Empty((await client.GetFromJsonAsync<PaymentResponse[]>("/api/payments"))!);

        await using var context = database.Open();
        Assert.Empty(await context.Jobs.ToListAsync());
        Assert.Empty(await context.PaymentEvents.ToListAsync());
    }

    [SqlServerFact]
    public async Task UnavailableValidatorPreservesOriginalButBlocksApprovalAndNotification()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var factory = OpenApi(database);
        await using var app = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddHttpClient<IDocumentValidator, DocumentValidator>()).UseSetting("Documents:Url", ""));
        using var client = await SignInAsync(app);
        var request = await ReadSeedRequestAsync(client);
        using var malformed = await client.PostAsJsonAsync("/api/invoices",
            request with { Pdf = "%PDF-1.7\n%%EOF"u8.ToArray() });
        await AssertProblemAsync(malformed, HttpStatusCode.BadRequest, "pdf");

        using var response = await client.PostAsJsonAsync("/api/invoices",
            request with { FileName = "../demo.pdf" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var invoice = (await response.Content.ReadFromJsonAsync<InvoiceResponse>())!;
        Assert.Equal("Unavailable", invoice.DocumentStatus);
        using var approval = await client.PostAsync($"/api/invoices/{invoice.Id}/approve", null);
        Assert.Equal(HttpStatusCode.NotFound, approval.StatusCode);
        await using var db = database.Open();
        var document = await db.InvoiceDocuments.SingleAsync();
        Assert.Equal("demo.pdf", document.FileName);
        Assert.Equal(request.Pdf, document.Original);
        Assert.Equal(SHA256.HashData(request.Pdf!), document.Sha256);
        Assert.False(await db.Notifications.AnyAsync());
        Assert.False(await db.Payments.AnyAsync());
        document.Original[0] ^= 1;
        db.Entry(document).Property(x => x.Original).IsModified = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [SqlServerFact]
    public async Task InvalidInputDuplicateAndMissingResourcesReturnProblemDetails()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = OpenApi(database);
        using var client = await SignInAsync(app);
        var request = await ReadSeedRequestAsync(client);

        using var invalidAmount = await client.PostAsJsonAsync("/api/invoices", request with { Amount = 0.001m });
        await AssertProblemAsync(invalidAmount, HttpStatusCode.BadRequest, "amount");
        using var tooLarge = await client.PostAsJsonAsync("/api/invoices", request with { Amount = 10_000_000_000_000_000m });
        await AssertProblemAsync(tooLarge, HttpStatusCode.BadRequest, "amount");
        using var unknownCondo = await client.PostAsJsonAsync("/api/invoices", request with { CondoId = Guid.NewGuid() });
        await AssertProblemAsync(unknownCondo, HttpStatusCode.BadRequest, "condoId");
        using var unknownSupplier = await client.PostAsJsonAsync("/api/invoices", request with { SupplierId = Guid.NewGuid() });
        await AssertProblemAsync(unknownSupplier, HttpStatusCode.BadRequest, "supplierId");
        using var invalidNumber = await client.PostAsJsonAsync("/api/invoices", request with { InvoiceNumber = new string('X', 65) });
        await AssertProblemAsync(invalidNumber, HttpStatusCode.BadRequest, "invoiceNumber");
        using var noPdf = await client.PostAsJsonAsync("/api/invoices", request with { Pdf = null });
        Assert.Equal(HttpStatusCode.BadRequest, noPdf.StatusCode);
        using var noDate = await client.PostAsJsonAsync("/api/invoices", request with { DueDate = default });
        await AssertProblemAsync(noDate, HttpStatusCode.BadRequest, "dueDate");

        using var malformedBody = new StringContent("{", Encoding.UTF8, "application/json");
        using var malformed = await client.PostAsync("/api/invoices", malformedBody);
        await AssertProblemAsync(malformed, HttpStatusCode.BadRequest);

        using var registered = await client.PostAsJsonAsync("/api/invoices", request);
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        using var duplicate = await client.PostAsJsonAsync("/api/invoices", request with { InvoiceNumber = "API-001" });
        await AssertProblemAsync(duplicate, HttpStatusCode.Conflict);
        await using var db = database.Open();
        var notice = await db.Notifications.SingleAsync();
        Assert.Equal(DemoUser.ApproverId, notice.UserId);
        Assert.NotNull(notice.InvoiceId);
        Assert.Null(notice.PaymentEventId);

        using var missing = await client.PostAsync($"/api/invoices/{Guid.NewGuid()}/approve", null);
        await AssertProblemAsync(missing, HttpStatusCode.NotFound);

        await using var context = database.Open();
        Assert.Equal(3, await context.Invoices.CountAsync());
        Assert.Empty(await context.Payments.ToListAsync());
    }

    [SqlServerFact]
    public async Task ConcurrentAndRepeatedApprovalsReturnSamePaymentAndOneEventAndJob()
    {
        await using var database = await TestDatabase.CreateAsync();
        var saveGate = new ConcurrentApprovalGate();
        await using var firstApp = OpenApi(database.ConnectionString, saveGate, provision: true);
        await using var secondApp = OpenApi(database.ConnectionString, saveGate, provision: true);
        using var setup = CreateHttpsClient(firstApp);
        var codes = (await MfaTests.EnrollAsync(setup)).RecoveryCodes;
        using var firstClient = await SignInAsync(firstApp, codes[0]);
        using var secondClient = await SignInAsync(secondApp, codes[1]);
        var request = await ReadSeedRequestAsync(firstClient);
        using var registration = await firstClient.PostAsJsonAsync("/api/invoices", request);
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        var invoice = (await registration.Content.ReadFromJsonAsync<InvoiceResponse>())!;
        var endpoint = $"/api/invoices/{invoice.Id}/approve";

        var approvals = await Task.WhenAll(ApproveAsync(firstClient), ApproveAsync(secondClient));
        Assert.Equal(approvals[0], approvals[1]);
        var payment = approvals[0];
        Assert.Equal(payment, await ApproveAsync(firstClient));

        Assert.Equal(PaymentStatus.Authorized, payment.Status);
        Assert.Equal("EUR", payment.Currency);
        Assert.Equal(invoice.Id, payment.InvoiceId);
        Assert.Equal(invoice.Amount, payment.Amount);
        Assert.Equal(new DateTimeOffset(2030, 7, 14, 22, 0, 0, TimeSpan.Zero), payment.ScheduledAt);
        Assert.Equal(payment, await firstClient.GetFromJsonAsync<PaymentResponse>($"/api/payments/{payment.Id}", JsonOptions));
        Assert.Equal(payment, Assert.Single((await firstClient.GetFromJsonAsync<PaymentResponse[]>("/api/payments", JsonOptions))!));

        var events = await firstClient.GetFromJsonAsync<PaymentEventResponse[]>($"/api/payments/{payment.Id}/events", JsonOptions);
        var approvalEvent = Assert.Single(events!);
        Assert.Null(approvalEvent.PreviousStatus);
        Assert.Equal(PaymentStatus.Authorized, approvalEvent.NewStatus);
        Assert.Equal(DemoUser.AdministratorId, approvalEvent.ActorUserId);
        Assert.NotEqual(Guid.Empty, approvalEvent.CorrelationId);

        await using var context = database.Open();
        Assert.Single(await context.Payments.ToListAsync());
        Assert.Single(await context.PaymentEvents.ToListAsync());
        var job = Assert.Single(await context.Jobs.ToListAsync());
        Assert.Equal((payment.Id, JobKind.Execute, JobStatus.Pending, payment.ScheduledAt),
            (job.PaymentId, job.Kind, job.Status, job.AvailableAt));
        var notice = Assert.Single(await context.Notifications.Where(n => n.PaymentEventId != null).ToListAsync());
        Assert.Equal((DemoUser.AdministratorId, approvalEvent.Id), (notice.UserId, notice.PaymentEventId));

        async Task<PaymentResponse> ApproveAsync(HttpClient client)
        {
            using var approval = await client.PostAsync(endpoint, null);
            Assert.Equal(HttpStatusCode.OK, approval.StatusCode);
            return (await approval.Content.ReadFromJsonAsync<PaymentResponse>(JsonOptions))!;
        }
    }

    [SqlServerFact]
    public async Task FailedInvoiceNotificationRollsBackValidation()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.Open();
        await context.Database.ExecuteSqlRawAsync(
            """
            CREATE TRIGGER fail_notice_insert ON dbo.notifications AFTER INSERT AS
            BEGIN
                THROW 51000, 'Integration test notice failure', 1;
            END
            """);

        await using var app = OpenApi(database);
        using var client = await SignInAsync(app);
        var request = await ReadSeedRequestAsync(client);
        using var response = await client.PostAsJsonAsync("/api/invoices", request);
        await AssertProblemAsync(response, HttpStatusCode.InternalServerError);
        Assert.Equal("Pending", (await context.InvoiceDocuments.SingleAsync()).Status);
        Assert.Empty(await context.Notifications.ToListAsync());
    }

    [SqlServerFact]
    public async Task FailedJobInsertRollsBackApprovalAndReturnsGenericProblem()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.Open();
        var invoice = await context.Invoices.OrderBy(x => x.Id).FirstAsync();

        context.InvoiceDocuments.Add(TestDocuments.Valid(invoice.Id));
        await context.SaveChangesAsync();

        // Fail the job write after the payment insert on this disposable database.
        await context.Database.ExecuteSqlRawAsync(
            """
            CREATE TRIGGER fail_job_insert ON dbo.jobs AFTER INSERT AS
            BEGIN
                THROW 51000, 'Integration test job write failure', 1;
            END
            """);

        await using var app = OpenApi(database);
        using var client = await SignInAsync(app);
        using var response = await client.PostAsync($"/api/invoices/{invoice.Id}/approve", null);
        await AssertProblemAsync(response, HttpStatusCode.InternalServerError);
        Assert.DoesNotContain("Integration test job write failure", await response.Content.ReadAsStringAsync());
        Assert.Empty(await context.Payments.ToListAsync());
        Assert.Empty(await context.PaymentEvents.ToListAsync());
        Assert.Empty(await context.Jobs.ToListAsync());
        Assert.Empty(await context.Notifications.ToListAsync());
    }

    [Fact]
    public async Task OpenApiPublishesPaymentManagementRoutes()
    {
        using var app = OpenApi("Server=localhost;Database=OpenApiOnly;Integrated Security=True");
        using var client = CreateHttpsClient(app);
        Assert.Contains("Swagger UI", await client.GetStringAsync("/swagger/index.html"));
        Assert.Contains("/openapi/v1.json", await client.GetStringAsync("/swagger/index.js"));
        using var document = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));
        Assert.Equal("bearer", document.RootElement.GetProperty("components").GetProperty("securitySchemes")
            .GetProperty("Bearer").GetProperty("scheme").GetString());
        var paths = document.RootElement.GetProperty("paths");
        Assert.True(paths.GetProperty("/api/condos").GetProperty("get").GetProperty("security")[0].TryGetProperty("Bearer", out _));
        Assert.False(paths.GetProperty("/api/auth/login").GetProperty("post").TryGetProperty("security", out _));
        Assert.True(paths.GetProperty("/api/suppliers").TryGetProperty("get", out _));
        Assert.True(paths.GetProperty("/api/invoices").TryGetProperty("post", out _));
        Assert.True(paths.GetProperty("/api/invoices/{id}/approve").TryGetProperty("post", out _));
        Assert.True(paths.GetProperty("/api/payments/{id}/events").TryGetProperty("get", out _));
        Assert.True(paths.GetProperty("/api/notifications").GetProperty("get").GetProperty("security")[0].TryGetProperty("Bearer", out _));
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    internal static readonly byte[] TestSigningKey = RandomNumberGenerator.GetBytes(64);
    internal static readonly string TestPassword = $"Aa1!{Convert.ToHexString(RandomNumberGenerator.GetBytes(24))}";

    private static WebApplicationFactory<Program> OpenApi(TestDatabase database) => OpenApi(database.ConnectionString, provision: true);

    internal static HttpClient CreateHttpsClient(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    internal const string Email = "admin@condopaymentmanager.test";
    internal static readonly string EnrollmentCode = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    internal const string ApproverEmail = "approver@condopaymentmanager.test";
    internal static readonly string ApproverPassword = $"Aa1!{Convert.ToHexString(RandomNumberGenerator.GetBytes(24))}";
    internal static readonly string ApproverCode = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private static readonly string ReplayKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    private static readonly string Ring = CreateRing();

    private static string CreateRing()
    {
        var directory = Directory.CreateTempSubdirectory("condo-mfa-");
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=Test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddDays(1));
        File.WriteAllBytes(Path.Combine(directory.FullName, "test.pfx"), certificate.Export(X509ContentType.Pfx, TestPassword));
        AppDomain.CurrentDomain.ProcessExit += (_, _) => directory.Delete(recursive: true);
        return directory.FullName;
    }

    private static async Task<HttpClient> SignInAsync(WebApplicationFactory<Program> factory, string? recoveryCode = null)
    {
        var client = CreateHttpsClient(factory);
        recoveryCode ??= (await MfaTests.EnrollAsync(client)).RecoveryCodes[0];
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { Email, Password = TestPassword, recoveryCode });
        response.EnsureSuccessStatusCode();
        using var token = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            token.RootElement.GetProperty("accessToken").GetString());
        return client;
    }

    internal static WebApplicationFactory<Program> OpenApi(string connectionString, IInterceptor? interceptor = null,
        bool provision = false, bool withApprover = false) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureServices(services => services.AddSingleton<IDocumentValidator, TestDocuments>());
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                var settings = new Dictionary<string, string?>
                {
                    ["ConnectionStrings:CondoPaymentManager"] = connectionString,
                    ["Authentication:SigningKey"] = Convert.ToBase64String(TestSigningKey),
                    ["Authentication:DemoPassword"] = provision ? TestPassword : null,
                    [$"Authentication:EnrollmentCodes:{DemoUser.AdministratorId:D}"] = EnrollmentCode,
                    ["Authentication:ApproverPassword"] = withApprover ? ApproverPassword : null,
                    [$"Authentication:EnrollmentCodes:{DemoUser.ApproverId:D}"] = ApproverCode,
                    ["Authentication:ReplayKey"] = ReplayKey,
                    ["Authentication:KeyRing"] = Ring,
                    ["Authentication:ProtectionCertificate"] = Path.Combine(Ring, "test.pfx"),
                    ["Authentication:ProtectionPassword"] = TestPassword,
                    ["Logging:EventLog:LogLevel:Default"] = "None",
                };

                configuration.AddInMemoryCollection(settings);
            });
            if (interceptor is not null)
            {
                builder.ConfigureServices(services =>
                    services.ConfigureDbContext<PaymentDbContext>(options => options.AddInterceptors(interceptor)));
            }
        });

    internal sealed class ConcurrentApprovalGate : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int pendingApprovals;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<Payment>().Any(entry => entry.State == EntityState.Added))
            {
                // Both requests must reach the database write before either can commit.
                if (Interlocked.Increment(ref pendingApprovals) == 2)
                {
                    release.SetResult();
                }

                await release.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
            }

            return result;
        }
    }

    internal static async Task<RegisterInvoiceRequest> ReadSeedRequestAsync(HttpClient client)
    {
        var condos = await client.GetFromJsonAsync<CondoResponse[]>("/api/condos");
        var suppliers = await client.GetFromJsonAsync<SupplierResponse[]>("/api/suppliers");
        Assert.Equal(2, condos!.Length);
        Assert.Equal(2, suppliers!.Length);
        return new RegisterInvoiceRequest(condos[0].Id, suppliers[0].Id, "  API-001  ", 42.12m, new DateOnly(2030, 7, 15), "demo.pdf", TestDocuments.Signed);
    }

    private static async Task AssertProblemAsync(
        HttpResponseMessage response, HttpStatusCode status, string? errorField = null)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal((int)status, document.RootElement.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(document.RootElement.GetProperty("title").GetString()));
        if (errorField is not null)
        {
            Assert.True(document.RootElement.GetProperty("errors").TryGetProperty(errorField, out _));
        }
    }
}

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Threading.Channels;
using CondoPaymentManager.Api;
using CondoPaymentManager.Core;
using CondoPaymentManager.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CondoPaymentManager.Tests;

public sealed class NotificationTests
{
    [Theory]
    [InlineData("legacy", HttpStatusCode.Unauthorized)]
    [InlineData("missing", HttpStatusCode.Unauthorized)]
    [InlineData("expired", HttpStatusCode.Unauthorized)]
    [InlineData("non-administrator", HttpStatusCode.Forbidden)]
    public async Task HubAndHistoryEnforceRolePolicy(string scenario, HttpStatusCode expected)
    {
        using var app = OpenApp("Server=localhost;Database=AuthenticationOnly;Integrated Security=True");
        using var client = RestApiTests.CreateHttpsClient(app);
        if (scenario != "missing")
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.CreateToken(scenario));
        }

        using var negotiate = await client.PostAsync("/hubs/notifications/negotiate?negotiateVersion=1", null);
        using var history = await client.GetAsync("/api/notifications");
        using var read = await client.PutAsync($"/api/notifications/{Guid.NewGuid()}/read", null);
        Assert.Equal(expected, negotiate.StatusCode);
        Assert.Equal(expected, history.StatusCode);
        Assert.Equal(expected, read.StatusCode);
    }

    [Fact]
    public async Task QueryTokenIsRejectedOutsideHubTransportPath()
    {
        using var app = OpenApp("Server=localhost;Database=AuthenticationOnly;Integrated Security=True");
        using var client = RestApiTests.CreateHttpsClient(app);
        var token = AuthenticationTests.CreateToken("valid");
        using var history = await client.GetAsync($"/api/notifications?access_token={token}");
        using var negotiate = await client.PostAsync($"/hubs/notifications/negotiate?access_token={token}", null);
        Assert.Equal(HttpStatusCode.Unauthorized, history.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, negotiate.StatusCode);
    }

    [Fact]
    public async Task ServerClosesAnEstablishedWebSocketWhenItsQueryTokenExpires()
    {
        using var app = OpenApp("Server=localhost;Database=AuthenticationOnly;Integrated Security=True");
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var socketClient = app.Server.CreateWebSocketClient();
        await using var hub = new HubConnectionBuilder()
            .WithUrl($"https://localhost{Notifications.HubPath}", HttpTransportType.WebSockets, options =>
            {
                options.SkipNegotiation = true;
                options.WebSocketFactory = (context, cancellationToken) =>
                {
                    var token = AuthenticationTests.CreateToken("valid", DateTime.UtcNow.AddSeconds(6));
                    var uri = new UriBuilder(context.Uri) { Query = $"access_token={token}" }.Uri;
                    return new ValueTask<System.Net.WebSockets.WebSocket>(socketClient.ConnectAsync(uri, cancellationToken));
                };
            }).Build();
        hub.Closed += _ =>
        {
            closed.TrySetResult();
            return Task.CompletedTask;
        };

        await hub.StartAsync(deadline.Token);
        Assert.Equal(HubConnectionState.Connected, hub.State);
        await closed.Task.WaitAsync(deadline.Token);
        Assert.Equal(HubConnectionState.Disconnected, hub.State);
    }

    [SqlServerFact]
    public async Task TwoSessionsReceiveCommittedRowsAndCanRecoverOverRestAfterRestart()
    {
        await using var database = await TestDatabase.CreateAsync();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var cancellationToken = deadline.Token;
        using (var app = OpenApp(database.ConnectionString))
        {
            var token = AuthenticationTests.CreateToken("valid");
            await using var desktop = CreateConnection(app, token);
            await using var mobile = CreateConnection(app, token);
            var desktopEvents = Subscribe(desktop);
            var mobileEvents = Subscribe(mobile);
            var desktopReceipts = SubscribeReads(desktop);
            var mobileReceipts = SubscribeReads(mobile);
            await desktop.StartAsync(cancellationToken);
            await mobile.StartAsync(cancellationToken);

            var payment = await ApproveAsync(database, cancellationToken);
            var dispatcher = ActivatorUtilities.CreateInstance<NotificationDispatcher>(app.Services);
            await dispatcher.DispatchBatchAsync(cancellationToken);
            var first = await desktopEvents.ReadAsync(cancellationToken);
            Assert.Equal(payment.Id, first.PaymentId);
            Assert.Equal("Authorized", first.Status);
            Assert.Equal(first, await mobileEvents.ReadAsync(cancellationToken));

            using var readClient = RestApiTests.CreateHttpsClient(app);
            readClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var readPath = $"/api/notifications/{first.Id}/read";
            var updates = await Task.WhenAll(MarkReadAsync(readClient, readPath, cancellationToken),
                MarkReadAsync(readClient, readPath, cancellationToken));
            Assert.Equal(updates[0], updates[1]);
            Assert.Equal(updates[0], await desktopReceipts.ReadAsync(cancellationToken));
            Assert.Equal(updates[0], await mobileReceipts.ReadAsync(cancellationToken));
            using var unknown = await readClient.PutAsync($"/api/notifications/{Guid.NewGuid()}/read", null, cancellationToken);
            Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);

            await mobile.StopAsync(cancellationToken);
            var worker = new PaymentProcessingService(
                new EfPaymentProcessingStore(database.Open, TimeProvider.System,
                    Microsoft.Extensions.Logging.Abstractions.NullLogger<EfPaymentProcessingStore>.Instance),
                new SimulatedPaymentProvider(database.Open, TimeProvider.System, SimulationMode.Success),
                TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(1));
            await worker.RunAsync(JobKind.Execute, cancellationToken);
            // End the API instance before it can dispatch the worker's committed notification.
        }

        using var restarted = OpenApp(database.ConnectionString);
        var restartedToken = AuthenticationTests.CreateToken("valid");
        await using var returning = CreateConnection(restarted, restartedToken);
        var returningEvents = Subscribe(returning);
        await returning.StartAsync(cancellationToken);
        var retry = ActivatorUtilities.CreateInstance<NotificationDispatcher>(restarted.Services);
        await retry.DispatchBatchAsync(cancellationToken);
        var executed = await returningEvents.ReadAsync(cancellationToken);
        Assert.Equal("Executed", executed.Status);

        using var client = RestApiTests.CreateHttpsClient(restarted);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", restartedToken);
        var page = await client.GetFromJsonAsync<NotificationPage>("/api/notifications", cancellationToken);
        Assert.NotNull(page);
        Assert.Equal(2, page.Items.Length);
        Assert.Equal(1, page.UnreadCount);
        Assert.Null(page.NextOffset);
        Assert.Contains(executed, page.Items);
        Assert.NotNull(Assert.Single(page.Items, item => item.Status == "Authorized").ReadAt);
        using var invalidOffset = await client.GetAsync("/api/notifications?offset=-1", cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, invalidOffset.StatusCode);
        await using var db = database.Open();
        Assert.Equal(2, await db.Notifications.CountAsync(item => item.UserId == DemoUser.AdministratorId && item.DispatchedAt != null, cancellationToken));
        Assert.Equal(1, await db.MockTransactions.CountAsync(cancellationToken));
    }

    [SqlServerFact]
    public async Task HistoryCursorKeepsItsBoundaryWhenNewNotificationsArrive()
    {
        await using var database = await TestDatabase.CreateAsync();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var cancellationToken = deadline.Token;
        using var app = OpenApp(database.ConnectionString);
        using var client = RestApiTests.CreateHttpsClient(app);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.CreateToken("valid"));
        var payment = await ApproveAsync(database, cancellationToken);
        await using var writer = database.Open();
        var timestamp = DateTimeOffset.UtcNow.AddMinutes(-1);
        var originalIds = new HashSet<Guid>();
        for (var index = 0; index < 52; index++)
        {
            originalIds.Add(await AddNoticeAsync(writer, payment.Id, timestamp, cancellationToken));
        }

        var first = (await client.GetFromJsonAsync<NotificationPage>("/api/notifications", cancellationToken))!;
        Assert.Equal(50, first.Items.Length);
        Assert.Equal(first.Items[^1].Id, first.NextCursor);
        var inserted = await AddNoticeAsync(writer, payment.Id, DateTimeOffset.UtcNow.AddMinutes(1), cancellationToken);

        var shifted = (await client.GetFromJsonAsync<NotificationPage>("/api/notifications?offset=50", cancellationToken))!;
        Assert.Equal(first.Items[^1].Id, shifted.Items[0].Id);

        var next = (await client.GetFromJsonAsync<NotificationPage>(
            $"/api/notifications?after={first.NextCursor}", cancellationToken))!;
        Assert.Equal(3, next.Items.Length);
        Assert.Null(next.NextCursor);
        Assert.Empty(first.Items.Select(item => item.Id).Intersect(next.Items.Select(item => item.Id)));
        Assert.True(originalIds.IsSubsetOf(first.Items.Concat(next.Items).Select(item => item.Id)));
        Assert.DoesNotContain(next.Items, item => item.Id == inserted);

        var refreshed = (await client.GetFromJsonAsync<NotificationPage>("/api/notifications", cancellationToken))!;
        Assert.Equal(inserted, refreshed.Items[0].Id);
        using var ambiguous = await client.GetAsync($"/api/notifications?offset=0&after={first.NextCursor}", cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, ambiguous.StatusCode);
    }

    [SqlServerFact]
    public async Task OutOfOrderCommitAndRollbackAreHandledByRepeatedPendingQueries()
    {
        await using var database = await TestDatabase.CreateAsync();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var cancellationToken = deadline.Token;
        await using var reader = database.Open();
        // Row-versioned reads let the test observe the newer commit while the older transaction is open.
        await reader.Database.ExecuteSqlRawAsync(
            "DECLARE @sql nvarchar(max) = N'ALTER DATABASE ' + QUOTENAME(DB_NAME()) + ' SET ALLOW_SNAPSHOT_ISOLATION ON'; EXEC(@sql);",
            cancellationToken);
        var payment = await ApproveAsync(database, cancellationToken);
        await reader.Notifications.ExecuteDeleteAsync(cancellationToken);
        await using var older = database.Open();
        await using var lateCommit = await older.Database.BeginTransactionAsync(cancellationToken);
        var olderNotice = await AddNoticeAsync(older, payment.Id, DateTimeOffset.UtcNow.AddMinutes(-3), cancellationToken);
        await using var newer = database.Open();
        var newerNotice = await AddNoticeAsync(newer, payment.Id, DateTimeOffset.UtcNow.AddMinutes(-2), cancellationToken);
        await using (var reverted = await newer.Database.BeginTransactionAsync(cancellationToken))
        {
            await AddNoticeAsync(newer, payment.Id, DateTimeOffset.UtcNow.AddMinutes(-1), cancellationToken);
            await reverted.RollbackAsync(cancellationToken);
        }

        var store = new EfNotificationStore(reader);
        await using (var snapshot = await reader.Database.BeginTransactionAsync(System.Data.IsolationLevel.Snapshot, cancellationToken))
        {
            Assert.Equal(newerNotice, Assert.Single(await store.PendingAsync(10, cancellationToken)).Id);
            await snapshot.CommitAsync(cancellationToken);
        }

        await store.MarkDispatchedAsync(newerNotice, DateTimeOffset.UtcNow, cancellationToken);
        await lateCommit.CommitAsync(cancellationToken);
        Assert.Equal(olderNotice, Assert.Single(await store.PendingAsync(10, cancellationToken)).Id);
        Assert.Empty(await store.ListAsync(Guid.NewGuid(), 0, 10, cancellationToken));
        Assert.Null(await store.MarkReadAsync(Guid.NewGuid(), olderNotice, DateTimeOffset.UtcNow, cancellationToken));
        Assert.Equal(2, await store.CountUnreadAsync(DemoUser.AdministratorId, cancellationToken));
    }

    [SqlServerFact]
    public async Task FailedSignalRSendLeavesPendingRowWithoutChangingPayment()
    {
        await using var database = await TestDatabase.CreateAsync();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var cancellationToken = deadline.Token;
        using var app = OpenApp(database.ConnectionString).WithWebHostBuilder(builder => builder.ConfigureServices(
            services => services.AddSingleton<HubLifetimeManager<NotificationHub>, FailFirstSend>()));
        var payment = await ApproveAsync(database, cancellationToken);
        var dispatcher = ActivatorUtilities.CreateInstance<NotificationDispatcher>(app.Services);
        await dispatcher.DispatchBatchAsync(cancellationToken);
        await using var db = database.Open();
        var store = new EfNotificationStore(db);
        var pending = Assert.Single(await store.PendingAsync(10, cancellationToken));
        Assert.Equal(payment.Id, pending.PaymentId);

        await dispatcher.DispatchBatchAsync(cancellationToken);
        Assert.Empty(await store.PendingAsync(10, cancellationToken));
        Assert.Equal(pending.Id, Assert.Single(await store.ListAsync(DemoUser.AdministratorId, 0, 10, cancellationToken)).Id);
        Assert.Equal(PaymentStatus.Authorized, (await db.Payments.SingleAsync(cancellationToken)).Status);
        Assert.Empty(await db.MockTransactions.ToListAsync(cancellationToken));
    }

    private static WebApplicationFactory<Program> OpenApp(string connectionString) =>
        RestApiTests.OpenApi(connectionString).WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            // Run dispatch explicitly so tests control the timing relative to commits and connections.
            var worker = services.Single(service => service.ServiceType == typeof(IHostedService) &&
                service.ImplementationType == typeof(NotificationDispatcher));
            services.Remove(worker);
        }));

    internal static HubConnection CreateConnection(WebApplicationFactory<Program> app, string token) =>
        new HubConnectionBuilder().WithUrl($"https://localhost{Notifications.HubPath}", HttpTransportType.LongPolling, options =>
        {
            options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            options.HttpMessageHandlerFactory = _ => app.Server.CreateHandler();
        }).Build();

    internal static ChannelReader<NotificationResponse> Subscribe(HubConnection connection)
    {
        var channel = Channel.CreateUnbounded<NotificationResponse>();
        connection.On<NotificationResponse>(Notifications.Received, notice => channel.Writer.TryWrite(notice));
        return channel.Reader;
    }

    private static ChannelReader<NotificationReadResponse> SubscribeReads(HubConnection connection)
    {
        var channel = Channel.CreateUnbounded<NotificationReadResponse>();
        connection.On<NotificationReadResponse>(Notifications.Read, receipt => channel.Writer.TryWrite(receipt));
        return channel.Reader;
    }

    private static async Task<NotificationReadResponse> MarkReadAsync(HttpClient client, string path,
        CancellationToken cancellationToken)
    {
        using var response = await client.PutAsync(path, null, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<NotificationReadResponse>(cancellationToken))!;
    }

    private static async Task<Payment> ApproveAsync(TestDatabase database, CancellationToken cancellationToken)
    {
        await using var db = database.Open();
        var invoice = await db.Invoices.OrderBy(item => item.DueDate).FirstAsync(cancellationToken);
        db.InvoiceDocuments.Add(TestDocuments.Valid(invoice.Id));
        await db.SaveChangesAsync(cancellationToken);
        var service = new PaymentManagementService(new EfPaymentManagementStore(db), TimeProvider.System, new TestDocuments());
        return (await service.ApproveAsync(invoice.Id, Guid.NewGuid(), DemoUser.AdministratorId, cancellationToken))!;
    }

    private static async Task<Guid> AddNoticeAsync(PaymentDbContext db, Guid paymentId, DateTimeOffset createdAt,
        CancellationToken cancellationToken)
    {
        var paymentEvent = new PaymentEvent
        {
            Id = Guid.NewGuid(), PaymentId = paymentId, NewStatus = PaymentStatus.Authorized,
            EventType = "SyntheticTest", CreatedAt = createdAt, CorrelationId = Guid.NewGuid(),
        };
        var notification = new Notification
        {
            Id = Guid.NewGuid(), UserId = DemoUser.AdministratorId, PaymentEventId = paymentEvent.Id,
            Message = "Notifica sintetica", CreatedAt = createdAt,
        };
        db.AddRange(paymentEvent, notification);
        await db.SaveChangesAsync(cancellationToken);
        return notification.Id;
    }

    private sealed class FailFirstSend(ILogger<DefaultHubLifetimeManager<NotificationHub>> logger)
        : DefaultHubLifetimeManager<NotificationHub>(logger)
    {
        private int attempts;

        public override Task SendUserAsync(string userId, string methodName, object?[] args,
            CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref attempts) == 1)
            {
                throw new IOException("Synthetic send failure.");
            }

            return base.SendUserAsync(userId, methodName, args, cancellationToken);
        }
    }
}

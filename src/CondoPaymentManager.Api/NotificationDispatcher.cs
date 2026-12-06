using CondoPaymentManager.Core;
using Microsoft.AspNetCore.SignalR;

namespace CondoPaymentManager.Api;

internal sealed class NotificationDispatcher(IServiceScopeFactory scopes, IHubContext<NotificationHub> hub,
    TimeProvider clock, IConfiguration configuration, ILogger<NotificationDispatcher> logger) : BackgroundService
{
    private const int BatchSize = 50;
    private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(
            Math.Clamp(configuration.GetValue("Notifications:PollSeconds", 2), 1, 60)), clock);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await DispatchBatchAsync(stoppingToken);
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogWarning("Cannot read pending notifications ({ExceptionType})", exception.GetType().Name);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Host shutdown.
        }
    }

    internal async Task DispatchBatchAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<INotificationStore>();
        var pending = await store.PendingAsync(BatchSize, cancellationToken);
        foreach (var item in pending)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                using var send = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                send.CancelAfter(SendTimeout);
                await hub.Clients.User(item.UserId.ToString("D")).SendAsync(
                    Notifications.Received, NotificationResponse.From(item), send.Token);
                await store.MarkDispatchedAsync(item.Id, clock.GetUtcNow(), cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning("Notification {NotificationId} for event {EventId}, correlation {CorrelationId}, remains pending ({ExceptionType})",
                    item.Id, item.PaymentEventId, item.CorrelationId, exception.GetType().Name);
            }
        }
    }
}

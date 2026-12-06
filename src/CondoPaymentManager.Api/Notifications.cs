using CondoPaymentManager.Core;
using Microsoft.AspNetCore.SignalR;

namespace CondoPaymentManager.Api;

internal static class Notifications
{
    internal const string HubPath = "/hubs/notifications";
    internal const string Received = "NotificationReceived";
    internal const string Read = "NotificationRead";
    private const int PageSize = 50;

    internal static void MapNotifications(this WebApplication app)
    {
        app.MapHub<NotificationHub>(HubPath, options => options.CloseOnAuthenticationExpiration = true)
            .RequireAuthorization(ApiAuthentication.AdministratorPolicy);
        app.MapGet("/api/notifications", async (int? offset, Guid? after, HttpContext context, INotificationStore store,
            CancellationToken cancellationToken) =>
        {
            if (offset is < 0 or > int.MaxValue - PageSize || (offset is not null && after is not null))
            {
                return Results.Problem(statusCode: 400, title: "Posizione delle notifiche non valida.");
            }

            context.Response.Headers.CacheControl = "no-store";
            var userId = ApiAuthentication.GetSubject(context.User);
            var items = await store.ListAsync(userId, offset ?? 0, PageSize + 1, cancellationToken, after);
            var unreadCount = await store.CountUnreadAsync(userId, cancellationToken);
            var hasMore = items.Length > PageSize;
            return Results.Ok(new NotificationPage(items.Take(PageSize).Select(NotificationResponse.From).ToArray(),
                hasMore && after is null ? (offset ?? 0) + PageSize : null, unreadCount,
                hasMore ? items[PageSize - 1].Id : null));
        })
            .WithTags("Notifiche")
            .Produces<NotificationPage>()
            .ProducesProblem(400)
            .RequireAuthorization(ApiAuthentication.AdministratorPolicy);

        app.MapPut("/api/notifications/{id:guid}/read", MarkReadAsync)
            .WithTags("Notifiche")
            .WithSummary("Registra la lettura di una notifica del destinatario autenticato")
            .Produces<NotificationReadResponse>()
            .ProducesProblem(404)
            .RequireAuthorization(ApiAuthentication.AdministratorPolicy);
    }

    private static async Task<IResult> MarkReadAsync(Guid id, HttpContext context, INotificationStore store,
        IHubContext<NotificationHub> hub, TimeProvider clock, ILogger<NotificationHub> logger,
        CancellationToken cancellationToken)
    {
        var userId = ApiAuthentication.GetSubject(context.User);
        var readAt = await store.MarkReadAsync(userId, id, clock.GetUtcNow(), cancellationToken);
        if (readAt is null)
        {
            return Results.Problem(statusCode: 404, title: "Notifica non trovata.");
        }

        var receipt = new NotificationReadResponse(id, readAt.Value);
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await hub.Clients.User(userId.ToString("D")).SendAsync(Read, receipt, timeout.Token);
        }
        catch (Exception exception)
        {
            // The read is already committed and can be recovered over REST.
            logger.LogWarning("Cannot broadcast read status of notification {NotificationId} ({ExceptionType})",
                id, exception.GetType().Name);
        }

        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(receipt);
    }
}

internal sealed class NotificationHub : Hub;

internal sealed class NotificationUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection) => connection.User.Identity?.IsAuthenticated == true
        ? ApiAuthentication.GetSubject(connection.User).ToString("D")
        : null;
}

internal sealed record NotificationResponse(Guid Id, Guid PaymentId, Guid InvoiceId, string Message,
    string Status, DateTimeOffset CreatedAt, DateTimeOffset? ReadAt)
{
    internal static NotificationResponse From(NotificationItem item) =>
        new(item.Id, item.PaymentId, item.InvoiceId, item.Message, item.Status.ToString(), item.CreatedAt, item.ReadAt);
}

internal sealed record NotificationPage(NotificationResponse[] Items, int? NextOffset, int UnreadCount, Guid? NextCursor);
internal sealed record NotificationReadResponse(Guid Id, DateTimeOffset ReadAt);

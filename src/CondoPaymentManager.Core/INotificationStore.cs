namespace CondoPaymentManager.Core;

public interface INotificationStore
{
    Task<NotificationItem[]> ListAsync(Guid userId, int offset, int limit, CancellationToken cancellationToken,
        Guid? after = null);
    Task<int> CountUnreadAsync(Guid userId, CancellationToken cancellationToken);
    Task<DateTimeOffset?> MarkReadAsync(Guid userId, Guid id, DateTimeOffset readAt, CancellationToken cancellationToken);
    Task<NotificationItem[]> PendingAsync(int limit, CancellationToken cancellationToken);
    Task MarkDispatchedAsync(Guid id, DateTimeOffset dispatchedAt, CancellationToken cancellationToken);
}

public sealed record NotificationItem(Guid Id, Guid UserId, Guid? PaymentEventId, Guid? CorrelationId,
    Guid? PaymentId, Guid InvoiceId, string Message, PaymentStatus? Status, DateTimeOffset CreatedAt, DateTimeOffset? ReadAt);

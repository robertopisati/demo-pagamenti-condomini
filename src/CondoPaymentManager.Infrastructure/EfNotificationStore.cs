using CondoPaymentManager.Core;
using Microsoft.EntityFrameworkCore;

namespace CondoPaymentManager.Infrastructure;

public sealed class EfNotificationStore(PaymentDbContext db) : INotificationStore
{
    public Task<NotificationItem[]> ListAsync(Guid userId, int offset, int limit, CancellationToken cancellationToken,
        Guid? after = null)
    {
        var notices = db.Notifications.Where(n => n.UserId == userId);
        if (after is Guid cursor)
        {
            // Compare both sort keys in SQL Server, including its ordering of uniqueidentifier.
            notices = from notice in notices
                      from anchor in db.Notifications
                      where anchor.UserId == userId && anchor.Id == cursor &&
                            (notice.CreatedAt < anchor.CreatedAt ||
                             (notice.CreatedAt == anchor.CreatedAt && notice.Id.CompareTo(anchor.Id) < 0))
                      select notice;
        }

        return Project(notices.OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Skip(offset).Take(limit)).ToArrayAsync(cancellationToken);
    }

    public Task<NotificationItem[]> PendingAsync(int limit, CancellationToken cancellationToken) =>
        Project(db.Notifications.Where(n => n.DispatchedAt == null)
            .OrderBy(n => n.CreatedAt).ThenBy(n => n.Id).Take(limit))
            .ToArrayAsync(cancellationToken);

    public Task<int> CountUnreadAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Notifications.CountAsync(n => n.UserId == userId && n.ReadAt == null, cancellationToken);

    public async Task<DateTimeOffset?> MarkReadAsync(Guid userId, Guid id, DateTimeOffset readAt,
        CancellationToken cancellationToken)
    {
        var recipientNotice = db.Notifications.Where(n => n.Id == id && n.UserId == userId);
        var updated = await recipientNotice.Where(n => n.ReadAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(n => n.ReadAt, readAt), cancellationToken);
        return updated == 1
            ? readAt
            : await recipientNotice.Select(n => n.ReadAt).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task MarkDispatchedAsync(Guid id, DateTimeOffset dispatchedAt, CancellationToken cancellationToken) =>
        await db.Notifications.Where(n => n.Id == id && n.DispatchedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(n => n.DispatchedAt, dispatchedAt), cancellationToken);

    private IQueryable<NotificationItem> Project(IQueryable<Notification> notifications) =>
        from notification in notifications
        join paymentEvent in db.PaymentEvents on notification.PaymentEventId equals paymentEvent.Id into events
        from paymentEvent in events.DefaultIfEmpty()
        join payment in db.Payments on paymentEvent.PaymentId equals payment.Id into payments
        from payment in payments.DefaultIfEmpty()
        select new NotificationItem(notification.Id, notification.UserId, notification.PaymentEventId,
            paymentEvent == null ? null : paymentEvent.CorrelationId, payment == null ? null : payment.Id,
            notification.InvoiceId ?? payment.InvoiceId, notification.Message, paymentEvent == null ? null : paymentEvent.NewStatus, notification.CreatedAt, notification.ReadAt);
}

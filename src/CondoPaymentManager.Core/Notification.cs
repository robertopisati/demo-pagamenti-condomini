namespace CondoPaymentManager.Core;

public sealed class Notification
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; }
    public Guid? InvoiceId { get; init; }
    public Guid? PaymentEventId { get; init; }
    public required string Message { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? DispatchedAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
}

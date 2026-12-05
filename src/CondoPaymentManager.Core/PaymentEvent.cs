namespace CondoPaymentManager.Core;

public sealed class PaymentEvent
{
    public Guid Id { get; init; }
    public Guid PaymentId { get; init; }
    public PaymentStatus? PreviousStatus { get; init; }
    public PaymentStatus NewStatus { get; init; }
    public required string EventType { get; init; }
    public Guid CorrelationId { get; init; }
    public Guid? ActorUserId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

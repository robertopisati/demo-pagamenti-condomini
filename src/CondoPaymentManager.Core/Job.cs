namespace CondoPaymentManager.Core;

public sealed class Job
{
    public Guid Id { get; init; }
    public Guid PaymentId { get; init; }
    public JobKind Kind { get; init; }
    public JobStatus Status { get; set; }
    public DateTimeOffset AvailableAt { get; set; }
    public DateTimeOffset? LeaseUntil { get; set; }
    public Guid? ClaimToken { get; set; }
    public int Attempts { get; set; }
}

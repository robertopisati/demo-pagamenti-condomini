namespace CondoPaymentManager.Core;

public sealed class Condo
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; }
    public required string Name { get; init; }
}

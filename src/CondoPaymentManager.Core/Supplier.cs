namespace CondoPaymentManager.Core;

public sealed class Supplier
{
    public Guid Id { get; init; }
    public required string Name { get; init; }
    public required string ExternalCode { get; init; }
}

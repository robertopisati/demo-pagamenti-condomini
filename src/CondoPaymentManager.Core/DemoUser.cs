namespace CondoPaymentManager.Core;

public sealed class DemoUser
{
    public static readonly Guid AdministratorId = Guid.Parse("10000000-0000-0000-0000-000000000001");

    public Guid Id { get; init; }
    public required string DisplayName { get; init; }
}

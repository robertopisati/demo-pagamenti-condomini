namespace CondoPaymentManager.Core;

public sealed class DemoUser
{
    public static readonly Guid AdministratorId = Guid.Parse("10000000-0000-0000-0000-000000000001");

    public static readonly Guid ApproverId = Guid.Parse("10000000-0000-0000-0000-000000000002");
    public const string Administrator = "Administrator";
    public const string InvoiceApprover = "InvoiceApprover";

    public Guid Id { get; init; }
    public required string DisplayName { get; init; }
}

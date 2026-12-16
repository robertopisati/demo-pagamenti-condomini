namespace CondoPaymentManager.Infrastructure;

public sealed class UsedAuthenticatorCode
{
    public Guid UserId { get; init; }
    public required byte[] CodeFingerprint { get; init; }
    public DateTime ExpiresAtUtc { get; init; }
}

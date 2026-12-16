using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using CondoPaymentManager.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

namespace CondoPaymentManager.Api;

internal sealed class MfaProtection
{
    private readonly byte[] replayKey;
    private readonly IDataProtector protector;

    public MfaProtection(IConfiguration configuration)
    {
        var section = configuration.GetRequiredSection("Authentication");
        replayKey = Convert.FromBase64String(section["ReplayKey"] ?? "");
        if (replayKey.Length != 32 || !Directory.Exists(section["KeyRing"]))
        {
            throw new InvalidOperationException("Configure the persistent MFA key ring and replay key.");
        }

        var certificate = X509CertificateLoader.LoadPkcs12FromFile(section["ProtectionCertificate"]!,
            section["ProtectionPassword"], X509KeyStorageFlags.EphemeralKeySet);
        var provider = DataProtectionProvider.Create(new DirectoryInfo(section["KeyRing"]!), builder =>
            builder.SetApplicationName("CondoPaymentManager.Mfa").ProtectKeysWithCertificate(certificate)
                .UnprotectKeysWithAnyCertificate(certificate));
        // A changed replay key must fail closed instead of silently bypassing outstanding fingerprints.
        protector = provider.CreateProtector("Identity.v1", Convert.ToHexString(SHA256.HashData(replayKey)));
    }

    public IDataProtector ForUser(Guid id, string purpose) => protector.CreateProtector(id.ToString("N"), purpose);

    public byte[] Fingerprint(Guid id, string code) =>
        HMACSHA256.HashData(replayKey, Encoding.ASCII.GetBytes($"{id:N}:{code}"));
}

// Identity serializes recovery codes as one token. Protect that value at the store boundary,
// keeping the framework's generation, comparison and redemption logic intact.
internal sealed class ProtectedUserStore(PaymentDbContext database, MfaProtection protection)
    : UserStore<ApplicationUser, IdentityRole<Guid>, PaymentDbContext, Guid>(database)
{
    public override Task SetTokenAsync(ApplicationUser user, string loginProvider, string name, string? value,
        CancellationToken cancellationToken) =>
        base.SetTokenAsync(user, loginProvider, name, value is null ? null :
            protection.ForUser(user.Id, $"store:{loginProvider}:{name}").Protect(value), cancellationToken);

    public override async Task<string?> GetTokenAsync(ApplicationUser user, string loginProvider, string name,
        CancellationToken cancellationToken)
    {
        var value = await base.GetTokenAsync(user, loginProvider, name, cancellationToken);
        return value is null ? null : protection.ForUser(user.Id, $"store:{loginProvider}:{name}").Unprotect(value);
    }
}

using System.Security.Cryptography;
using System.Text;
using CondoPaymentManager.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CondoPaymentManager.Api;

internal sealed record LoginRequest(string? Email, string? Password, string? Totp, string? RecoveryCode);
internal sealed record StartRequest(string? Email, string? Password, string? EnrollmentCode);
internal sealed record ConfirmRequest(string? Email, string? Ticket, string? Totp);
internal sealed record EnrollmentResponse(string Key, string Ticket);
internal sealed record RecoveryResponse(string[] RecoveryCodes);

internal sealed class MfaAuthentication(PaymentDbContext db, UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn, MfaProtection protection, IConfiguration configuration,
    JwtIssuer issuer, TimeProvider clock)
{
    public async Task<IResult> StartAsync(StartRequest request)
    {
        if (!ValidCredentials(request.Email, request.Password) || request.EnrollmentCode is not { Length: > 0 and <= 256 })
            return Invalid();

        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = await LockUserAsync(request.Email!);
        if (user is null || user.TwoFactorEnabled) return Denied();

        var expected = configuration[$"Authentication:EnrollmentCodes:{user.Id:D}"];
        if (!await users.CheckPasswordAsync(user, request.Password!) || expected is not { Length: >= 32 } ||
            !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(request.EnrollmentCode)))
        {
            return await FailedAsync(user);
        }

        // Retries and concurrent starts must never replace a pending or active key.
        var key = await users.GetAuthenticatorKeyAsync(user);
        if (key is null)
        {
            Ensure(await users.ResetAuthenticatorKeyAsync(user));
            key = await users.GetAuthenticatorKeyAsync(user) ?? throw new InvalidOperationException("Missing authenticator key.");
        }

        var ticket = TicketProtector(user).Protect(key, TimeSpan.FromMinutes(5));
        await transaction.CommitAsync();
        return Results.Ok(new EnrollmentResponse(key, ticket));
    }

    public async Task<IResult> ConfirmAsync(ConfirmRequest request)
    {
        if (request.Email is not { Length: > 0 and <= 256 } || request.Ticket is not { Length: > 0 and <= 2048 })
            return Invalid();

        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = await LockUserAsync(request.Email);
        if (user is null || user.TwoFactorEnabled) return Denied();

        string pending;
        try
        {
            pending = TicketProtector(user).Unprotect(request.Ticket);
        }
        catch (CryptographicException)
        {
            return Denied();
        }

        if (pending != await users.GetAuthenticatorKeyAsync(user)) return Denied();
        if (!await ConsumeTotpAsync(user, request.Totp)) return await FailedAsync(user);

        Ensure(await users.SetTwoFactorEnabledAsync(user, true));
        var codes = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
        if (codes is null) throw new InvalidOperationException("Recovery code generation failed.");
        Ensure(await users.ResetAccessFailedCountAsync(user));
        await transaction.CommitAsync();
        return Results.Ok(new RecoveryResponse(codes.ToArray()));
    }

    public async Task<IResult> LoginAsync(LoginRequest request)
    {
        if (!ValidCredentials(request.Email, request.Password) ||
            (request.Totp is null) == (request.RecoveryCode is null)) return Invalid();

        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = await LockUserAsync(request.Email!);
        if (user is null) return Denied();

        // Password-only success must not reset the shared failure counter.
        if (!await users.CheckPasswordAsync(user, request.Password!)) return await FailedAsync(user);
        if (!user.TwoFactorEnabled) return Denied();

        var valid = request.RecoveryCode is { } recovery
            ? recovery is { Length: > 0 and <= 64 } && (await users.RedeemTwoFactorRecoveryCodeAsync(user, recovery)).Succeeded
            : await ConsumeTotpAsync(user, request.Totp);
        if (!valid) return await FailedAsync(user);

        var roles = await users.GetRolesAsync(user);
        if (roles.Count != 1) return Denied();

        Ensure(await users.ResetAccessFailedCountAsync(user));
        await transaction.CommitAsync();
        return Results.Ok(issuer.Issue(user.Id, roles[0]));
    }

    private async Task<ApplicationUser?> LockUserAsync(string email)
    {
        var normalized = users.NormalizeEmail(email.Trim());
        // Acquire the update lock before reading any Identity state, including recovery tokens.
        var user = await db.Users.FromSqlInterpolated(
            $"SELECT * FROM AspNetUsers WITH (UPDLOCK) WHERE NormalizedEmail = {normalized}").SingleOrDefaultAsync();
        return user is not null && await signIn.CanSignInAsync(user) && !await users.IsLockedOutAsync(user) ? user : null;
    }

    private ITimeLimitedDataProtector TicketProtector(ApplicationUser user) =>
        protection.ForUser(user.Id, $"enrollment:{user.SecurityStamp}").ToTimeLimitedDataProtector();

    private async Task<bool> ConsumeTotpAsync(ApplicationUser user, string? input)
    {
        if (input is not { Length: >= 6 and <= 16 }) return false;
        var code = input.Replace(" ", "").Replace("-", "");
        if (code.Length != 6 || !code.All(char.IsAsciiDigit) ||
            !await users.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, code)) return false;

        var now = clock.GetUtcNow().UtcDateTime;
        var codes = db.Set<UsedAuthenticatorCode>().Where(x => x.UserId == user.Id);
        await codes.Where(x => x.ExpiresAtUtc <= now).ExecuteDeleteAsync();
        var fingerprint = protection.Fingerprint(user.Id, code);
        if (await codes.AnyAsync(x => x.CodeFingerprint == fingerprint)) return false;

        // Identity accepts +/- two 30-second steps. Cover all five steps plus one extra.
        db.Add(new UsedAuthenticatorCode
        {
            UserId = user.Id,
            CodeFingerprint = fingerprint,
            ExpiresAtUtc = now.AddSeconds(180),
        });
        await db.SaveChangesAsync();
        return true;
    }

    private async Task<IResult> FailedAsync(ApplicationUser user)
    {
        Ensure(await users.AccessFailedAsync(user));
        await db.Database.CurrentTransaction!.CommitAsync();
        return Denied();
    }

    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException("Identity update failed.");
    }

    private static bool ValidCredentials(string? email, string? password) =>
        !string.IsNullOrWhiteSpace(email) && email.Length <= 256 && password is { Length: > 0 and <= 256 };

    private static IResult Invalid() => Results.Problem(statusCode: 400, title: "Dati di autenticazione incompleti o non validi.");
    private static IResult Denied() => Results.Problem(statusCode: 401, title: "Accesso non riuscito.");
}

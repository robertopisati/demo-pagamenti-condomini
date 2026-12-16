using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace CondoPaymentManager.Api;

internal sealed class JwtIssuer(string issuer, string audience, SymmetricSecurityKey key, TimeProvider clock)
{
    internal const int LifetimeSeconds = 15 * 60;

    internal TokenValidationParameters ValidationParameters => new()
    {
        RoleClaimType = "role",
        ValidateIssuer = true,
        ValidIssuer = issuer,
        ValidateAudience = true,
        ValidAudience = audience,
        IgnoreTrailingSlashWhenValidatingAudience = false,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = key,
        RequireSignedTokens = true,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ValidateLifetime = true,
        RequireExpirationTime = true,
        ClockSkew = TimeSpan.Zero,
    };

    internal AccessTokenResponse Issue(Guid userId, string role)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var handler = new JwtSecurityTokenHandler();
        var token = handler.CreateEncodedJwt(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Subject = new ClaimsIdentity([
                new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
                new Claim("role", role),
                new Claim("amr", "mfa"),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            ]),
            IssuedAt = now,
            NotBefore = now,
            Expires = now.AddSeconds(LifetimeSeconds),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
        });

        return new AccessTokenResponse(token, JwtBearerDefaults.AuthenticationScheme, LifetimeSeconds, role);
    }

    internal static JwtIssuer FromConfiguration(IConfiguration configuration, TimeProvider clock)
    {
        var issuer = configuration["Authentication:Issuer"];
        var audience = configuration["Authentication:Audience"];
        var encodedKey = configuration["Authentication:SigningKey"] ?? string.Empty;
        var keyBuffer = new byte[encodedKey.Length];

        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience) ||
            !Convert.TryFromBase64String(encodedKey, keyBuffer, out var bytesWritten) || bytesWritten < 32)
        {
            throw new InvalidOperationException(
                "Configure Authentication issuer, audience and a base64 signing key of at least 32 random bytes. See README.md.");
        }

        return new JwtIssuer(issuer, audience, new SymmetricSecurityKey(keyBuffer[..bytesWritten]), clock);
    }
}

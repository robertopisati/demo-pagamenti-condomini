using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Threading.RateLimiting;
using CondoPaymentManager.Core;
using CondoPaymentManager.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace CondoPaymentManager.Api;

internal static class ApiAuthentication
{
    internal const string ApprovalPolicy = "InvoiceApproval";
    internal const string AdministratorPolicy = "PaymentManagementAdministrator";
    internal const string LoginRateLimit = "Login";
    internal const string DemoUserName = "demo-admin";

    internal static void AddApiAuthentication(this IServiceCollection services)
    {
        services.AddIdentityCore<ApplicationUser>(options =>
        {
            options.User.RequireUniqueEmail = true;
            options.Password.RequiredLength = 12;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
        })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<PaymentDbContext>()
            .AddSignInManager()
            .AddTokenProvider<AuthenticatorTokenProvider<ApplicationUser>>(TokenOptions.DefaultAuthenticatorProvider);
        services.AddSingleton<MfaProtection>();
        services.AddScoped<IUserStore<ApplicationUser>, ProtectedUserStore>();
        services.AddScoped<MfaAuthentication>();

        services.AddSingleton(provider => JwtIssuer.FromConfiguration(
            provider.GetRequiredService<IConfiguration>(), provider.GetRequiredService<TimeProvider>()));
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<JwtIssuer>((options, issuer) =>
            {
                options.MapInboundClaims = false;
                options.IncludeErrorDetails = false;
                options.TokenValidationParameters = issuer.ValidationParameters;
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var browserTransport = HttpMethods.IsGet(context.Request.Method) ||
                            context.HttpContext.Features.Get<IHttpExtendedConnectFeature>() is
                                { IsExtendedConnect: true, Protocol: "websocket" };
                        if (browserTransport && context.Request.Path.Equals(Notifications.HubPath) &&
                            !context.Request.Headers.ContainsKey("Authorization") &&
                            context.Request.Query.TryGetValue("access_token", out var token) && token.Count == 1)
                        {
                            context.Token = token[0];
                        }

                        return Task.CompletedTask;
                    },
                    OnTokenValidated = context =>
                    {
                        if (context.Principal?.HasClaim("amr", "mfa") != true ||
                            !TryGetSubject(context.Principal, out _))
                        {
                            context.Fail("Invalid subject.");
                        }

                        return Task.CompletedTask;
                    },
                };
            });

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser().Build())
            .AddPolicy(AdministratorPolicy, policy => policy.RequireAuthenticatedUser()
                .RequireRole(DemoUser.Administrator))
            .AddPolicy(ApprovalPolicy, policy => policy.RequireAuthenticatedUser()
                .RequireRole(DemoUser.Administrator, DemoUser.InvoiceApprover));

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(LoginRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 10,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));
        });
    }

    private static bool TryGetSubject(ClaimsPrincipal principal, out Guid subject) =>
        Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out subject) && subject != Guid.Empty;

    internal static Guid GetSubject(ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);

    internal static void MapAuthentication(this WebApplication app)
    {
        var group = app.MapGroup("/api/auth").AllowAnonymous().RequireRateLimiting(LoginRateLimit)
            .WithTags("Autenticazione");
        group.MapPost("/login", (LoginRequest request, MfaAuthentication service) => service.LoginAsync(request))
            .Produces<AccessTokenResponse>().WithSummary("Accedi con due fattori");
        group.MapPost("/enrollment/start", (StartRequest request, MfaAuthentication service) => service.StartAsync(request))
            .Produces<EnrollmentResponse>().WithSummary("Configura Authenticator");
        group.MapPost("/enrollment/confirm", (ConfirmRequest request, MfaAuthentication service) => service.ConfirmAsync(request))
            .Produces<RecoveryResponse>().WithSummary("Attiva Authenticator e genera i codici di recupero");
        group.ProducesProblem(400).ProducesProblem(401).ProducesProblem(429);
    }

    internal static async Task ProvisionDemoUsersAsync(this WebApplication app)
    {
        _ = app.Services.GetRequiredService<JwtIssuer>();
        await ProvisionAsync(app, DemoUser.AdministratorId, DemoUserName, "admin@condopaymentmanager.test",
            DemoUser.Administrator, app.Configuration["Authentication:DemoPassword"]);
        await ProvisionAsync(app, DemoUser.ApproverId, "demo-approver", "approver@condopaymentmanager.test",
            DemoUser.InvoiceApprover, app.Configuration["Authentication:ApproverPassword"]);
    }

    private static async Task ProvisionAsync(WebApplication app, Guid id, string name, string email, string role, string? password)
    {
        if (string.IsNullOrEmpty(password)) return;
        if (password is { Length: > 256 }) throw new InvalidOperationException("Demo password too long.");
        using var scope = app.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = await db.Users.FromSqlInterpolated(
            $"SELECT * FROM AspNetUsers WITH (UPDLOCK, HOLDLOCK) WHERE Id = {id}").SingleOrDefaultAsync();
        if (user is null)
        {
            user = new ApplicationUser { Id = id, UserName = name, Email = email };
            EnsureProvisioned(await users.CreateAsync(user, password));
        }
        else if (user.Email is null)
        {
            EnsureProvisioned(await users.SetEmailAsync(user, email));
            // M3bis shipped this public Development fallback. Never accept it as a new password.
            if (await users.CheckPasswordAsync(user, "amministratore"))
            {
                EnsureProvisioned(await users.ChangePasswordAsync(user, "amministratore", password));
            }
        }

        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        if (!await roles.RoleExistsAsync(role))
            EnsureProvisioned(await roles.CreateAsync(new IdentityRole<Guid>(role) { Id = Guid.NewGuid() }));
        if (!await users.IsInRoleAsync(user, role))
            EnsureProvisioned(await users.AddToRoleAsync(user, role));

        // Also check a pending key so a missing key ring cannot strand an unfinished enrollment.
        var authenticatorKey = await users.GetAuthenticatorKeyAsync(user);
        if (user.TwoFactorEnabled && string.IsNullOrEmpty(authenticatorKey))
        {
            throw new InvalidOperationException("Restore the MFA key material before starting the API.");
        }

        await transaction.CommitAsync();
    }

    private static void EnsureProvisioned(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Cannot provision the demo account. Identity errors: {string.Join(", ", result.Errors.Select(error => error.Code))}.");
        }
    }
}

internal sealed record AccessTokenResponse(string AccessToken, string TokenType, int ExpiresIn, string Role);

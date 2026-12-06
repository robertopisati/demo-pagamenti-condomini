using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Threading.RateLimiting;
using CondoPaymentManager.Core;
using CondoPaymentManager.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;

namespace CondoPaymentManager.Api;

internal static class ApiAuthentication
{
    internal const string AdministratorPolicy = "PaymentManagementAdministrator";
    internal const string LoginRateLimit = "Login";
    internal const string DemoUserName = "demo-admin";

    internal static void AddApiAuthentication(this IServiceCollection services)
    {
        services.AddIdentityCore<ApplicationUser>(options =>
        {
            options.Password.RequiredLength = 12;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
        })
            .AddEntityFrameworkStores<PaymentDbContext>()
            .AddSignInManager();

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
                        if (context.Principal is null || !TryGetSubject(context.Principal, out _))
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
                .RequireAssertion(context => TryGetSubject(context.User, out var subject) &&
                    subject == DemoUser.AdministratorId));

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

    internal static void MapAuthentication(this WebApplication app) =>
        app.MapPost("/api/auth/login", LoginAsync)
            .AllowAnonymous()
            .RequireRateLimiting(LoginRateLimit)
            .WithTags("Autenticazione")
            .WithSummary("Accedi con l'account dimostrativo")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

    private static async Task<Results<Ok<AccessTokenResponse>, ProblemHttpResult>> LoginAsync(
        LoginRequest request, HttpContext context, UserManager<ApplicationUser> users,
        SignInManager<ApplicationUser> signIn, JwtIssuer issuer)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (string.IsNullOrWhiteSpace(request.UserName) || request.UserName.Length > 256 ||
            string.IsNullOrEmpty(request.Password) || request.Password.Length > 256)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Credenziali non valide.");
        }

        var user = await users.FindByNameAsync(request.UserName);
        if (user is null || !(await signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true)).Succeeded)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Accesso non riuscito.");
        }

        return TypedResults.Ok(issuer.Issue(user.Id));
    }

    internal static async Task ProvisionDemoAdministratorAsync(this WebApplication app)
    {
        // Validate signing configuration before accepting requests.
        _ = app.Services.GetRequiredService<JwtIssuer>();
        var localPassword = app.Environment.IsDevelopment()
            ? app.Configuration["Authentication:LocalDemoPassword"]
            : null;
        var password = app.Configuration["Authentication:DemoPassword"];
        var useLocalPassword = string.IsNullOrEmpty(password) && !string.IsNullOrEmpty(localPassword);
        if (useLocalPassword)
        {
            password = localPassword;
        }

        if (string.IsNullOrEmpty(password))
        {
            return;
        }

        if (password.Length > 256)
        {
            throw new InvalidOperationException("The demo administrator password must have at most 256 characters.");
        }

        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var existing = await users.FindByIdAsync(DemoUser.AdministratorId.ToString());
        if (existing is not null)
        {
            if (useLocalPassword && app.Configuration.GetValue<bool>("Authentication:ResetLocalDemoPassword"))
            {
                var hasher = users.PasswordHasher;
                existing.PasswordHash = hasher.HashPassword(existing, password);
                existing.SecurityStamp = Guid.NewGuid().ToString();
                existing.AccessFailedCount = 0;
                existing.LockoutEnd = null;
                EnsureProvisioned(await users.UpdateAsync(existing));
            }

            return;
        }

        var user = new ApplicationUser
        {
            Id = DemoUser.AdministratorId,
            UserName = DemoUserName,
        };
        if (useLocalPassword)
        {
            // Only the public Development credential bypasses password complexity validation.
            user.PasswordHash = users.PasswordHasher.HashPassword(user, password);
        }

        EnsureProvisioned(useLocalPassword ? await users.CreateAsync(user) : await users.CreateAsync(user, password));
    }

    private static void EnsureProvisioned(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Cannot provision the demo administrator. Identity errors: {string.Join(", ", result.Errors.Select(error => error.Code))}.");
        }
    }
}

internal sealed record LoginRequest(string? UserName, string? Password);
internal sealed record AccessTokenResponse(string AccessToken, string TokenType, int ExpiresIn);

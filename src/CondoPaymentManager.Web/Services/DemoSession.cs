using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace CondoPaymentManager.Web.Services;

public sealed class DemoSession : AuthenticationStateProvider, IDisposable
{
    private static readonly AuthenticationState Anonymous = new(new ClaimsPrincipal(new ClaimsIdentity()));
    private AuthenticationState state = Anonymous;
    private Timer? expiryTimer;
    private string? token;
    private DateTimeOffset expiresAt;

    public const string Administrator = "Administrator";
    public const string Participants = Administrator + ",InvoiceApprover";
    public bool IsAdministrator => state.User.IsInRole(Administrator);
    public string Home => IsAdministrator ? "app" : "app/fatture";

    public bool Expired { get; private set; }

    public override Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        GetToken();
        return Task.FromResult(state);
    }

    public string? GetToken()
    {
        if (token is not null && DateTimeOffset.UtcNow >= expiresAt)
        {
            End(expired: true);
        }

        return token;
    }

    public void Start(string userName, LoginResponse response)
    {
        expiryTimer?.Dispose();
        token = response.AccessToken;
        expiresAt = DateTimeOffset.UtcNow.AddSeconds(response.ExpiresIn);
        Expired = false;
        state = new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, userName), new Claim(ClaimTypes.Role, response.Role)], "Bearer")));
        expiryTimer = new Timer(_ => Reject(response.AccessToken), null,
            TimeSpan.FromSeconds(response.ExpiresIn), Timeout.InfiniteTimeSpan);
        NotifyAuthenticationStateChanged(Task.FromResult(state));
    }

    public void Reject(string sentToken)
    {
        if (token == sentToken)
        {
            End(expired: true);
        }
    }

    public void End(bool expired = false)
    {
        expiryTimer?.Dispose();
        expiryTimer = null;
        token = null;
        Expired = expired;
        state = Anonymous;
        NotifyAuthenticationStateChanged(Task.FromResult(state));
    }

    public void Dispose() => expiryTimer?.Dispose();
}

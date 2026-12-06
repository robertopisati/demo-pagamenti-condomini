using CondoPaymentManager.Web.Services;
using Microsoft.AspNetCore.Components;

namespace CondoPaymentManager.Web.Components;

public abstract class LivePaymentPage : ApiPage, IDisposable
{
    [Inject] private LiveNotifications Notifications { get; set; } = default!;
    private bool pending;
    private bool refreshing;
    private bool disposed;

    protected abstract Task RefreshAsync();
    protected virtual bool IsAffected(Notice notice) => true;

    protected override void OnInitialized() => Notifications.Invalidated += Invalidate;

    protected Task RefreshForParametersAsync()
    {
        if (Busy)
        {
            pending = true;
            return Task.CompletedTask;
        }

        return RefreshAsync();
    }

    private void Invalidate(Notice? notice) => _ = InvokeAsync(() =>
    {
        if (!disposed && (notice is null || IsAffected(notice)))
        {
            pending = true;
            OnIdle();
        }
    });

    protected override void OnIdle()
    {
        if (pending && !Busy && !refreshing && !disposed)
        {
            _ = InvokeAsync(RefreshPendingAsync);
        }
    }

    private async Task RefreshPendingAsync()
    {
        refreshing = true;
        try
        {
            await Task.Yield();
            while (pending && !Busy && !disposed)
            {
                pending = false;
                await RefreshAsync();
                if (!disposed)
                {
                    StateHasChanged();
                }
            }
        }
        finally
        {
            refreshing = false;
        }
    }

    public void Dispose()
    {
        disposed = true;
        Notifications.Invalidated -= Invalidate;
    }
}

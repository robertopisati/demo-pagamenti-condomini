using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.SignalR.Client;
using System.Net;

namespace CondoPaymentManager.Web.Services;

public sealed record Notice(Guid Id, Guid PaymentId, Guid InvoiceId, string Message, string Status, DateTimeOffset CreatedAt,
    DateTimeOffset? ReadAt);
public sealed record NotificationPage(Notice[] Items, int? NextOffset, int UnreadCount);
public sealed record NoticeRead(Guid Id, DateTimeOffset ReadAt);

public sealed class LiveNotifications : IAsyncDisposable
{
    private readonly DemoSession session;
    private readonly PaymentApi api;
    private readonly Uri hubUri;
    private readonly ILogger<LiveNotifications> logger;
    private readonly Dictionary<Guid, Notice> notices = [];
    private readonly HashSet<Guid> readIds = [];
    private readonly SemaphoreSlim historyGate = new(1, 1);
    private CancellationTokenSource? lifetime;
    private Task connectionLoop = Task.CompletedTask;
    private string? activeToken;
    private bool started;
    private bool refreshPending;
    private bool refreshing;
    private int loadedOffset;

    public LiveNotifications(DemoSession session, PaymentApi api, NavigationManager navigation, ILogger<LiveNotifications> logger)
    {
        this.session = session;
        this.api = api;
        this.logger = logger;
        hubUri = navigation.ToAbsoluteUri("hubs/notifications");
    }

    public event Action? Changed;
    public event Action<Notice?>? Invalidated;
    public IEnumerable<Notice> Items => notices.Values.OrderByDescending(item => item.CreatedAt).ThenByDescending(item => item.Id);
    public int UnreadCount { get; private set; }
    public int? NextOffset { get; private set; }
    public string? ReadError { get; private set; }
    public Notice? Latest { get; private set; }
    public bool Connected { get; private set; }
    public bool HistoryUnavailable { get; private set; }

    public bool IsUnread(Guid id) => notices.ContainsKey(id) && !readIds.Contains(id);

    public void Start()
    {
        if (started)
        {
            return;
        }

        started = true;
        session.AuthenticationStateChanged += SessionChanged;
        ChangeSession();
    }

    public void Dismiss()
    {
        Latest = null;
        Changed?.Invoke();
    }

    public async Task MarkReadAsync(Guid id)
    {
        if (lifetime is null || readIds.Contains(id))
        {
            return;
        }

        var cancellationToken = lifetime.Token;
        ReadError = null;
        try
        {
            var receipt = await api.ReadNotificationAsync(id, cancellationToken);
            if (!cancellationToken.IsCancellationRequested && RememberRead(receipt.Id))
            {
                Changed?.Invoke();
                ScheduleRefresh();
            }
        }
        catch (ApiException) when (!cancellationToken.IsCancellationRequested)
        {
            ReadError = "Impossibile registrare la lettura della notifica. Riprova dallo storico.";
            Changed?.Invoke();
        }
        catch (Exception exception) when (cancellationToken.IsCancellationRequested &&
            exception is ApiException or OperationCanceledException)
        {
            // The session has ended.
        }
    }

    public Task ReloadAsync() => lifetime is { } source
        ? RefreshHistoryAsync(reloadLoadedPages: true, source.Token)
        : Task.CompletedTask;

    public async Task LoadOlderAsync()
    {
        if (lifetime is not { } source)
        {
            return;
        }

        var cancellationToken = source.Token;
        await historyGate.WaitAsync(cancellationToken);
        try
        {
            if (NextOffset is int offset)
            {
                var page = await api.NotificationsAsync(offset, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                Merge(page);
                loadedOffset = offset;
                NextOffset = page.NextOffset;
                Changed?.Invoke();
            }
        }
        finally
        {
            historyGate.Release();
        }
    }

    private void SessionChanged(Task<AuthenticationState> _) => ChangeSession();

    private void ChangeSession()
    {
        var token = session.GetToken();
        if (token == activeToken)
        {
            return;
        }

        activeToken = token;
        lifetime?.Cancel();
        lifetime = token is null ? null : new CancellationTokenSource();
        notices.Clear();
        readIds.Clear();
        refreshPending = false;
        UnreadCount = 0;
        NextOffset = null;
        loadedOffset = 0;
        ReadError = null;
        Latest = null;
        Connected = false;
        HistoryUnavailable = false;
        connectionLoop = RunSessionAsync(connectionLoop, token, lifetime);
        Changed?.Invoke();
    }

    private async Task RunSessionAsync(Task previous, string? token, CancellationTokenSource? source)
    {
        await previous;
        if (token is null || source is null)
        {
            return;
        }

        using (source)
        {
            var cancellationToken = source.Token;
            try
            {
                await RecoverAsync(cancellationToken);
                var delay = 1;
                while (!cancellationToken.IsCancellationRequested)
                {
                    try
                    {
                        await ConnectAsync(token, cancellationToken, () => delay = 1);
                    }
                    catch (HttpRequestException exception) when (
                        exception.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                    {
                        session.Reject(token);
                        return;
                    }
                    catch (Exception exception)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        logger.LogDebug("Notification connection interrupted ({ExceptionType})", exception.GetType().Name);
                    }
                    finally
                    {
                        if (!cancellationToken.IsCancellationRequested)
                        {
                            Connected = false;
                            Changed?.Invoke();
                        }
                    }

                    await Task.Delay(TimeSpan.FromSeconds(delay), cancellationToken);
                    delay = Math.Min(30, delay * 2);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Logout, session expiry, or application shutdown.
            }
            finally
            {
                if (lifetime == source)
                {
                    lifetime = null;
                }
            }
        }
    }

    private async Task ConnectAsync(string token, CancellationToken cancellationToken, Action connected)
    {
        await using var hub = new HubConnectionBuilder()
            .WithUrl(hubUri, options => options.AccessTokenProvider = () => Task.FromResult<string?>(token))
            .Build();
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        hub.Closed += _ =>
        {
            closed.TrySetResult();
            return Task.CompletedTask;
        };
        using var subscription = hub.On<Notice>("NotificationReceived", item =>
        {
            if (!cancellationToken.IsCancellationRequested && notices.TryAdd(item.Id, item))
            {
                if (item.ReadAt is not null)
                {
                    RememberRead(item.Id);
                }

                if (IsUnread(item.Id) && (Latest is null || item.CreatedAt >= Latest.CreatedAt))
                {
                    Latest = item;
                }

                Invalidated?.Invoke(item);
                Changed?.Invoke();
                ScheduleRefresh();
            }
        });
        using var readSubscription = hub.On<NoticeRead>("NotificationRead", receipt =>
        {
            if (!cancellationToken.IsCancellationRequested && RememberRead(receipt.Id))
            {
                Changed?.Invoke();
                ScheduleRefresh();
            }
        });

        await hub.StartAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        connected();
        Connected = true;
        Changed?.Invoke();
        await RecoverAsync(cancellationToken);
        await closed.Task.WaitAsync(cancellationToken);
    }

    private async Task RecoverAsync(CancellationToken cancellationToken)
    {
        await RefreshHistoryAsync(reloadLoadedPages: true, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        Invalidated?.Invoke(null);
    }

    private bool RememberRead(Guid id)
    {
        if (Latest?.Id == id)
        {
            Latest = null;
        }

        return readIds.Add(id);
    }

    private void Merge(NotificationPage page)
    {
        UnreadCount = page.UnreadCount;
        foreach (var item in page.Items)
        {
            notices[item.Id] = item;
            if (item.ReadAt is not null)
            {
                RememberRead(item.Id);
            }
        }
    }

    private void ScheduleRefresh()
    {
        refreshPending = true;
        if (!refreshing)
        {
            _ = RefreshFromSignalsAsync();
        }
    }

    private async Task RefreshFromSignalsAsync()
    {
        refreshing = true;
        try
        {
            while (refreshPending && lifetime is { } source)
            {
                refreshPending = false;
                try
                {
                    await RefreshHistoryAsync(reloadLoadedPages: false, source.Token);
                }
                catch (OperationCanceledException)
                {
                    // The previous session ended while a refresh was pending.
                }
            }
        }
        finally
        {
            refreshing = false;
        }
    }

    private async Task RefreshHistoryAsync(bool reloadLoadedPages, CancellationToken cancellationToken)
    {
        await historyGate.WaitAsync(cancellationToken);
        try
        {
            var previouslyLoaded = reloadLoadedPages ? notices.Keys.ToHashSet() : null;
            var offset = 0;
            do
            {
                var page = await api.NotificationsAsync(offset, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                Merge(page);
                previouslyLoaded?.ExceptWith(page.Items.Select(item => item.Id));
                if (offset >= loadedOffset || page.NextOffset is null)
                {
                    NextOffset = page.NextOffset;
                }

                offset = page.NextOffset ?? 0;
            }
            while (reloadLoadedPages && offset > 0 && offset <= loadedOffset);

            if (previouslyLoaded is not null)
            {
                foreach (var id in previouslyLoaded)
                {
                    notices.Remove(id);
                }
            }

            if (Latest is { } banner && notices.Values.Any(item =>
                item.PaymentId == banner.PaymentId && item.CreatedAt > banner.CreatedAt))
            {
                Latest = null;
            }

            HistoryUnavailable = false;
        }
        catch (ApiException) when (!cancellationToken.IsCancellationRequested)
        {
            HistoryUnavailable = true;
        }
        catch (ApiException) when (cancellationToken.IsCancellationRequested)
        {
            return;
        }
        finally
        {
            historyGate.Release();
        }

        Changed?.Invoke();
    }

    public async ValueTask DisposeAsync()
    {
        session.AuthenticationStateChanged -= SessionChanged;
        lifetime?.Cancel();
        await connectionLoop;
    }
}

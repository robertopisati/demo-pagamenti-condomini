using CondoPaymentManager.Web.Services;
using Microsoft.AspNetCore.Components;

namespace CondoPaymentManager.Web.Components;

public abstract class ApiPage : ComponentBase
{
    [Inject] protected PaymentApi Api { get; set; } = default!;
    protected bool Busy { get; private set; }
    protected ApiException? Error { get; private set; }
    protected virtual void OnIdle() { }

    protected async Task RunAsync(Func<Task> action)
    {
        if (Busy)
        {
            return;
        }

        Busy = true;
        Error = null;
        try
        {
            await action();
        }
        catch (ApiException exception)
        {
            Error = exception;
        }
        finally
        {
            Busy = false;
            OnIdle();
        }
    }
}

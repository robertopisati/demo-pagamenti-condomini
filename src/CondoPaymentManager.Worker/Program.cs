using System.Globalization;
using System.Runtime.InteropServices;
using CondoPaymentManager.Core;
using CondoPaymentManager.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

if (args is ["--help"])
{
    Console.WriteLine("Uso: CondoPaymentManager.Worker process|reconcile");
    return 0;
}

if (args.Length != 1 || args[0] is not ("process" or "reconcile"))
{
    Console.Error.WriteLine("Specificare process o reconcile. Usa --help per il comando.");
    return 2;
}

var connection = Environment.GetEnvironmentVariable("ConnectionStrings__CondoPaymentManager");
var modeName = Environment.GetEnvironmentVariable("PaymentWorker__Simulation") ?? nameof(SimulationMode.Success);
if (string.IsNullOrWhiteSpace(connection) ||
    !Enum.GetNames<SimulationMode>().Contains(modeName, StringComparer.OrdinalIgnoreCase) ||
    !TryReadDuration("PaymentWorker__LeaseSeconds", 120, out var lease) ||
    !TryReadDuration("PaymentWorker__ReconciliationSeconds", 60, out var retryInterval))
{
    Console.Error.WriteLine("Verificare stringa di connessione, modalità di simulazione e durate del worker.");
    return 2;
}

using var cancellation = new CancellationTokenSource();
using var termination = OperatingSystem.IsWindows()
    ? null
    : PosixSignalRegistration.Create(PosixSignal.SIGTERM, context =>
    {
        context.Cancel = true;
        cancellation.Cancel();
    });
ConsoleCancelEventHandler cancel = (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};
Console.CancelKeyPress += cancel;
using var logs = LoggerFactory.Create(builder => builder.AddJsonConsole());
var logger = logs.CreateLogger("PaymentWorker");
try
{
    var options = new DbContextOptionsBuilder<PaymentDbContext>().UseSqlServer(connection).Options;
    PaymentDbContext OpenContext() => new(options);
    var clock = TimeProvider.System;
    var store = new EfPaymentProcessingStore(OpenContext, clock, logs.CreateLogger<EfPaymentProcessingStore>());
    var provider = new SimulatedPaymentProvider(OpenContext, clock, Enum.Parse<SimulationMode>(modeName, true));
    var service = new PaymentProcessingService(store, provider, lease, retryInterval);
    await service.RunAsync(args[0] == "process" ? JobKind.Execute : JobKind.Reconcile, cancellation.Token);
    return 0;
}
catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
{
    logger.LogInformation("Payment batch cancelled");
    return 130;
}
catch (Exception error)
{
    logger.LogError("Payment batch stopped with {ErrorType}", error.GetType().Name);
    return 1;
}
finally
{
    Console.CancelKeyPress -= cancel;
}

static bool TryReadDuration(string key, int defaultSeconds, out TimeSpan duration)
{
    var value = Environment.GetEnvironmentVariable(key);
    var seconds = defaultSeconds;
    var valid = value is null || (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out seconds) && seconds > 0);
    duration = valid ? TimeSpan.FromSeconds(seconds) : TimeSpan.Zero;
    return valid;
}

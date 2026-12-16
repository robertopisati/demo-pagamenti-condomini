using System.Text.Json.Serialization;
using CondoPaymentManager.Api;
using CondoPaymentManager.Core;
using CondoPaymentManager.Infrastructure;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration.EnvironmentVariables;

var migrateOnly = args is ["--migrate"];
var builder = WebApplication.CreateBuilder(migrateOnly ? [] : args);
if (builder.Environment.IsDevelopment())
{
    // Generated local defaults must never override an existing environment variable or user secret.
    builder.Configuration.Sources.Insert(0, new EnvironmentVariablesConfigurationSource
    {
        Prefix = "CPM_LOCAL_",
    });
}

if (migrateOnly)
{
    // Compose runs this command before starting the API or enabling the worker.
    var options = new DbContextOptionsBuilder<PaymentDbContext>()
        .UseSqlServer(RequireConnectionString(builder.Configuration)).Options;
    await using var database = new PaymentDbContext(options);
    try
    {
        await database.Database.MigrateAsync();
        Console.WriteLine("Database migrations are up to date.");
    }
    catch (Exception exception)
    {
        Console.Error.WriteLine("Database migration failed ({0}).", exception.GetType().Name);
        Environment.ExitCode = 1;
    }

    return;
}

builder.Services.AddDbContext<PaymentDbContext>((services, options) =>
    options.UseSqlServer(services.GetRequiredService<IConfiguration>().GetConnectionString("CondoPaymentManager")));
builder.Services.AddScoped<IPaymentManagementStore, EfPaymentManagementStore>();
builder.Services.AddScoped<PaymentManagementService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = context =>
        context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier);
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
builder.Services.AddApiAuthentication();
// Hosting request-start diagnostics can include the browser's WebSocket query string.
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
builder.Logging.AddFilter("Microsoft.AspNetCore.Http.Connections", LogLevel.Warning);
builder.Services.AddSignalR();
builder.Services.AddSingleton<IUserIdProvider, NotificationUserIdProvider>();
builder.Services.AddScoped<INotificationStore, EfNotificationStore>();
builder.Services.AddHostedService<NotificationDispatcher>();
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<BearerOpenApi>();
    options.AddOperationTransformer<BearerOpenApi>();
});

var app = builder.Build();
_ = RequireConnectionString(app.Configuration);

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    SuppressDiagnosticsCallback = _ => true,
    ExceptionHandler = async context =>
    {
        var exception = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error;
        app.Logger.LogError("Unhandled {ExceptionType} during request {TraceId}",
            exception?.GetType().Name, context.TraceIdentifier);
        await Results.Problem(statusCode: StatusCodes.Status500InternalServerError).ExecuteAsync(context);
    },
});
app.UseStatusCodePages();
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api/auth"))
    {
        context.Response.Headers.CacheControl = "no-store";
    }

    if (!context.Request.IsHttps)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        return;
    }

    await next(context);
});
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "Condo Payment Manager v1");
        options.ConfigObject.ValidatorUrl = null;
    });
}

app.UseBlazorFrameworkFiles();
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapAuthentication();
app.MapPaymentManagement();
app.MapNotifications();
app.MapGet("/", () => Results.Redirect("/app")).AllowAnonymous();
app.MapFallbackToFile("/app/{*path:nonfile}", "index.html", new StaticFileOptions
{
    OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "no-cache",
}).AllowAnonymous();
await app.ProvisionDemoAdministratorAsync();
app.Run();

static string RequireConnectionString(IConfiguration configuration)
{
    var connectionString = configuration.GetConnectionString("CondoPaymentManager");
    return !string.IsNullOrWhiteSpace(connectionString)
        ? connectionString
        : throw new InvalidOperationException(
            "Configure ConnectionStrings:CondoPaymentManager in the API's development user secrets or set ConnectionStrings__CondoPaymentManager. See README.md.");
}

public partial class Program;

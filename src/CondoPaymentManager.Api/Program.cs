using System.Text.Json.Serialization;
using CondoPaymentManager.Api;
using CondoPaymentManager.Core;
using CondoPaymentManager.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.SignalR;

var builder = WebApplication.CreateBuilder(args);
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
if (string.IsNullOrWhiteSpace(app.Configuration.GetConnectionString("CondoPaymentManager")))
{
    throw new InvalidOperationException(
        "Configure ConnectionStrings:CondoPaymentManager in the API's development user secrets or set ConnectionStrings__CondoPaymentManager. See README.md.");
}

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

public partial class Program;

using System.Text.Json.Serialization;
using CondoPaymentManager.Api;
using CondoPaymentManager.Core;
using CondoPaymentManager.Infrastructure;
using Microsoft.EntityFrameworkCore;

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
builder.Services.AddOpenApi();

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
app.MapOpenApi();
if (app.Environment.IsDevelopment())
{
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "Condo Payment Manager v1");
        options.ConfigObject.ValidatorUrl = null;
    });
}

app.MapPaymentManagement();
app.Run();

public partial class Program;

using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using Kunuz.Api.Common;
using Kunuz.Application;
using Kunuz.Infrastructure;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.AddServerHeader = false;
    kestrel.Limits.MaxRequestBodySize = 1024 * 1024;   // plenty for JSON; the upload route sets its own limit
});

builder.Services.AddSerilog((_, logger) =>
{
    logger.ReadFrom.Configuration(builder.Configuration).Enrich.FromLogContext();
    if (builder.Environment.IsDevelopment()) logger.WriteTo.Console();
    else logger.WriteTo.Console(new RenderedCompactJsonFormatter());
});

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException(
        "ConnectionStrings:DefaultConnection is missing. Set it with User Secrets or the "
        + "ConnectionStrings__DefaultConnection environment variable.");

builder.Services.AddApplication();
builder.Services.AddInfrastructure(connectionString, builder.Configuration);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        // Send Arabic as plain UTF-8 instead of \uXXXX, which is three times the size.
        options.JsonSerializerOptions.Encoder = JavaScriptEncoder.Create(UnicodeRanges.All);
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        // Status-only results get their body from UseStatusCodePages, not ProblemDetails.
        options.SuppressMapClientErrors = true;
        options.InvalidModelStateResponseFactory = InvalidRequests.ToResponse;
    });

builder.Services.AddKunuzAuthentication();
builder.Services.AddKunuzCors(builder.Configuration, builder.Environment);
builder.Services.AddKunuzRateLimiting(builder.Configuration);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseTrustedProxies();   // first, so everything below sees the real client address and scheme
app.UseSecurityHeaders();
app.UseSerilogRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages(context => context.HttpContext.Response.WriteAsJsonAsync(
    ApiResponse.FromStatusCode(context.HttpContext.Response.StatusCode)));

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors();   // before the limiter and auth, so the browser can read their 429 and 401 responses
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

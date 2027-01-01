using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Dapper;
using EnterpriseBase.Application;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Common.Settings;
using EnterpriseBase.Infrastructure;
using EnterpriseBase.Infrastructure.Persistence;
using EnterpriseBase.Infrastructure.Persistence.Dapper;
using EnterpriseBase.WebAPI.Middleware;
using EnterpriseBase.WebAPI.Security;
using EnterpriseBase.WebAPI.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// 1. Pre-Startup Multi-Client Config Loader (1 Client = 1 Server)
//    Supports overriding via CLIENT_CONFIG_PATH env var or default appsettings.Client.json
// ---------------------------------------------------------------------------
var customClientConfigPath = Environment.GetEnvironmentVariable("CLIENT_CONFIG_PATH");
if (!string.IsNullOrWhiteSpace(customClientConfigPath))
{
    var resolvedPath = Path.IsPathRooted(customClientConfigPath)
        ? customClientConfigPath
        : Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, customClientConfigPath));

    builder.Configuration.AddJsonFile(resolvedPath, optional: false, reloadOnChange: false);
}
else
{
    builder.Configuration.AddJsonFile("appsettings.Client.json", optional: false, reloadOnChange: false);
}

builder.Configuration.AddEnvironmentVariables();

// Strongly-typed options with startup validation
builder.Services
    .AddOptions<ClientConfigurationOptions>()
    .Bind(builder.Configuration.GetSection(ClientConfigurationOptions.SectionName))
    .ValidateOnStart();

builder.Services
    .AddOptions<JwtSettings>()
    .Bind(builder.Configuration.GetSection(JwtSettings.SectionName))
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<JwtSettings>, JwtSettingsValidator>();

var clientConfig = builder.Configuration
    .GetSection(ClientConfigurationOptions.SectionName)
    .Get<ClientConfigurationOptions>()
    ?? throw new InvalidOperationException("Missing 'ClientConfiguration' section in client setup file.");

var jwtSettings = builder.Configuration
    .GetSection(JwtSettings.SectionName)
    .Get<JwtSettings>()
    ?? throw new InvalidOperationException("Missing 'JwtSettings' section in appsettings.json.");

// ---------------------------------------------------------------------------
// 2. Register Clean Architecture Layers & Security
// ---------------------------------------------------------------------------
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, clientConfig);
builder.Services.AddHostedService<TimeEngineBackgroundService>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.SecretKey)),
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();

// Rate limiting on auth endpoints to mitigate brute-force attempts
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsJsonAsync(
            ApiResponse<object>.Fail("Too many requests. Please wait a moment and try again.", "RATE_LIMITED"),
            token);
    };
    options.AddPolicy("auth", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });
builder.Services.AddOpenApi();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? ["http://localhost:5173"];
builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

var app = builder.Build();

// ---------------------------------------------------------------------------
// 3. Auto-Migration & Client Startup Seeder
// ---------------------------------------------------------------------------
using (var scope = app.Services.CreateScope())
{
    var initializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
    await initializer.InitializeAsync();
}

// ---------------------------------------------------------------------------
// 4. HTTP Pipeline
// ---------------------------------------------------------------------------
app.UseExceptionHandler();

// Baseline security headers
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    await next();
});

app.UseCors("FrontendPolicy");
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(options =>
    {
        options.Title = $"{clientConfig.Branding.AppName} ({clientConfig.ClientCode}) — API Reference";
    });
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapGet("/health/live", () => Results.Ok(new
{
    status = "Healthy",
    timestamp = DateTime.UtcNow
}));

app.MapGet("/health", async (ISqlConnectionFactory connectionFactory, CancellationToken ct) =>
{
    try
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        await lease.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT 1;", cancellationToken: ct));

        return Results.Ok(new
        {
            status = "Healthy",
            database = "Connected",
            clientCode = clientConfig.ClientCode,
            timestamp = DateTime.UtcNow
        });
    }
    catch (Exception ex)
    {
        return Results.Json(new
        {
            status = "Unhealthy",
            database = "Disconnected",
            error = app.Environment.IsDevelopment() ? ex.Message : "Database connectivity check failed.",
            timestamp = DateTime.UtcNow
        }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

// Serve built SPA static assets when present (single-container production deployments)
var wwwrootPath = Path.Combine(app.Environment.ContentRootPath, "wwwroot");
if (Directory.Exists(wwwrootPath))
{
    app.UseDefaultFiles();
    app.UseStaticFiles();
    app.MapFallbackToFile("index.html");
}

app.Run();

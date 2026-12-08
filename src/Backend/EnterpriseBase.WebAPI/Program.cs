using System.Text;
using System.Text.Json.Serialization;
using EnterpriseBase.Application;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Settings;
using EnterpriseBase.Infrastructure;
using EnterpriseBase.Infrastructure.Persistence;
using EnterpriseBase.Infrastructure.Persistence.Dapper;
using EnterpriseBase.WebAPI.Middleware;
using EnterpriseBase.WebAPI.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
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
    .Bind(builder.Configuration.GetSection(JwtSettings.SectionName));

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

    var dbUpRunner = scope.ServiceProvider.GetRequiredService<DbUpMigrationRunner>();
    dbUpRunner.RunMigrations();
}

// ---------------------------------------------------------------------------
// 4. HTTP Pipeline
// ---------------------------------------------------------------------------
app.UseExceptionHandler();
app.UseCors("FrontendPolicy");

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

app.MapGet("/health", () => Results.Ok(new
{
    status = "Healthy",
    clientCode = clientConfig.ClientCode,
    clientName = clientConfig.ClientName,
    databaseProvider = clientConfig.Database.Provider,
    timestamp = DateTime.UtcNow
}));

app.Run();

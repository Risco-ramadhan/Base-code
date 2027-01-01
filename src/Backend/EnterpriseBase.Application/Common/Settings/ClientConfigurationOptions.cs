using Microsoft.Extensions.Options;

namespace EnterpriseBase.Application.Common.Settings;

public sealed class ClientConfigurationOptions
{
    public const string SectionName = "ClientConfiguration";

    public string ClientId { get; set; } = string.Empty;
    public string ClientCode { get; set; } = string.Empty;
    public string ClientName { get; set; } = string.Empty;
    public string Edition { get; set; } = "Standard";
    public string EnvironmentLabel { get; set; } = "Production";
    public ClientDatabaseOptions Database { get; set; } = new();
    public InitialSuperAdminOptions InitialSuperAdmin { get; set; } = new();
    public ClientBrandingOptions Branding { get; set; } = new();
    public Dictionary<string, bool> Modules { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, bool> FeatureFlags { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public bool IsModuleEnabled(string? moduleName)
    {
        if (string.IsNullOrWhiteSpace(moduleName))
        {
            return true;
        }

        return Modules.TryGetValue(moduleName, out var enabled) && enabled;
    }

    public bool IsFeatureEnabled(string featureName, bool defaultValue = false)
    {
        return FeatureFlags.TryGetValue(featureName, out var enabled) ? enabled : defaultValue;
    }
}

public sealed class ClientDatabaseOptions
{
    public string Provider { get; set; } = "SqlServer";
    public string ConnectionString { get; set; } = string.Empty;
    public bool AutoMigrateOnStartup { get; set; } = true;
    public bool AutoSeedOnStartup { get; set; } = true;
}

public sealed class InitialSuperAdminOptions
{
    public string Username { get; set; } = "superadmin";
    public string FullName { get; set; } = "Super Administrator";
    public string Email { get; set; } = "admin@enterprise.local";
    public string Password { get; set; } = "AdminPassword123!";
}

public sealed class ClientBrandingOptions
{
    public string AppName { get; set; } = "EnterpriseBase";
    public string AppTagline { get; set; } = "Operations & Approval Workspace";
    public string LogoText { get; set; } = "ENTERPRISE";
    public string? LogoUrl { get; set; }
    public string PrimaryColor { get; set; } = "#1E3A5F";
    public string SecondaryColor { get; set; } = "#52525B";
    public string DefaultTheme { get; set; } = "light";
    public string Skin { get; set; } = "bordered";
    public string FooterCopyright { get; set; } = "© 2026 EnterpriseBase.";
}

public sealed class JwtSettings
{
    public const string SectionName = "JwtSettings";

    public string SecretKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = "EnterpriseBase";
    public string Audience { get; set; } = "EnterpriseBase.Client";
    public int AccessTokenExpirationMinutes { get; set; } = 30;
    public int RefreshTokenExpirationDays { get; set; } = 7;
}

public sealed class JwtSettingsValidator : IValidateOptions<JwtSettings>
{
    public ValidateOptionsResult Validate(string? name, JwtSettings options)
    {
        var failures = new List<string>();

        if (string.IsNullOrWhiteSpace(options.SecretKey) || options.SecretKey.Length < 32)
            failures.Add("JwtSettings:SecretKey must be at least 32 characters long.");

        if (string.IsNullOrWhiteSpace(options.Issuer))
            failures.Add("JwtSettings:Issuer is required.");

        if (string.IsNullOrWhiteSpace(options.Audience))
            failures.Add("JwtSettings:Audience is required.");

        if (options.AccessTokenExpirationMinutes is < 5 or > 1440)
            failures.Add("JwtSettings:AccessTokenExpirationMinutes must be between 5 and 1440.");

        if (options.RefreshTokenExpirationDays is < 1 or > 90)
            failures.Add("JwtSettings:RefreshTokenExpirationDays must be between 1 and 90.");

        return failures.Count > 0
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }
}

public sealed class ClientConfigurationValidator : IValidateOptions<ClientConfigurationOptions>
{
    private static readonly HashSet<string> SupportedProviders = new(StringComparer.OrdinalIgnoreCase)
    {
        "SqlServer",
        "Sqlite"
    };

    public ValidateOptionsResult Validate(string? name, ClientConfigurationOptions options)
    {
        var failures = new List<string>();

        if (string.IsNullOrWhiteSpace(options.ClientId))
            failures.Add("ClientConfiguration:ClientId is required.");

        if (string.IsNullOrWhiteSpace(options.ClientCode))
            failures.Add("ClientConfiguration:ClientCode is required.");

        if (string.IsNullOrWhiteSpace(options.ClientName))
            failures.Add("ClientConfiguration:ClientName is required.");

        if (string.IsNullOrWhiteSpace(options.Database.Provider) || !SupportedProviders.Contains(options.Database.Provider))
            failures.Add($"ClientConfiguration:Database:Provider must be one of: {string.Join(", ", SupportedProviders)}.");

        if (string.IsNullOrWhiteSpace(options.Database.ConnectionString))
            failures.Add("ClientConfiguration:Database:ConnectionString is required.");

        if (options.Database.AutoSeedOnStartup)
        {
            if (string.IsNullOrWhiteSpace(options.InitialSuperAdmin.Email))
                failures.Add("ClientConfiguration:InitialSuperAdmin:Email is required when AutoSeedOnStartup is true.");

            if (string.IsNullOrWhiteSpace(options.InitialSuperAdmin.Password) || options.InitialSuperAdmin.Password.Length < 8)
                failures.Add("ClientConfiguration:InitialSuperAdmin:Password must be at least 8 characters.");
        }

        return failures.Count > 0
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }
}

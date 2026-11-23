using EnterpriseBase.Application.Common.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EnterpriseBase.Infrastructure.ClientCustomizations;

/// <summary>
/// Implement this interface inside ClientCustomizations/Clients/{ClientName}/
/// to register client-specific service overrides or custom modules without touching core code.
/// </summary>
public interface IClientServiceInstaller
{
    string ClientCode { get; }
    string CustomizationName { get; }
    void InstallServices(IServiceCollection services, IConfiguration configuration, ClientConfigurationOptions clientConfig);
}

public sealed class ActiveClientCustomizations(IReadOnlyList<string> loadedNames)
{
    public IReadOnlyList<string> LoadedNames { get; } = loadedNames;
}

public static class ClientCustomizationRegistry
{
    public static IServiceCollection RegisterClientCustomizations(
        this IServiceCollection services,
        IConfiguration configuration,
        ClientConfigurationOptions clientConfig)
    {
        var installerType = typeof(IClientServiceInstaller);
        var loadedCustomizations = new List<string>();

        var installers = typeof(ClientCustomizationRegistry).Assembly
            .GetTypes()
            .Where(t => installerType.IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract)
            .Select(t => (IClientServiceInstaller)Activator.CreateInstance(t)!)
            .Where(i => i.ClientCode.Equals(clientConfig.ClientCode, StringComparison.OrdinalIgnoreCase))
            .ToList();

        foreach (var installer in installers)
        {
            installer.InstallServices(services, configuration, clientConfig);
            loadedCustomizations.Add($"{installer.CustomizationName} ({installer.ClientCode})");
        }

        services.AddSingleton(new ActiveClientCustomizations(loadedCustomizations));
        return services;
    }
}

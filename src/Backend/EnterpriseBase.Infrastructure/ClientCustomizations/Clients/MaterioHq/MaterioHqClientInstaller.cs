using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EnterpriseBase.Infrastructure.ClientCustomizations.Clients.MaterioHq;

/// <summary>
/// Example client-specific DI override for ClientCode "MATERIO-HQ".
/// Only activates when appsettings.Client.json has "ClientCode": "MATERIO-HQ".
/// </summary>
public sealed class MaterioHqClientInstaller : IClientServiceInstaller
{
    public string ClientCode => "MATERIO-HQ";
    public string CustomizationName => "MaterioHQ.DashboardEnricher";

    public void InstallServices(
        IServiceCollection services,
        IConfiguration configuration,
        ClientConfigurationOptions clientConfig)
    {
        services.Replace(ServiceDescriptor.Scoped<IClientDashboardEnricher, MaterioHqDashboardEnricher>());
    }
}

public sealed class MaterioHqDashboardEnricher : IClientDashboardEnricher
{
    public string GetWelcomeSubtitle(ClientConfigurationOptions config) =>
        $"Welcome to {config.ClientName} HQ Control Center — powered by .NET 10 Clean Architecture & Materio Vuetify 3.";

    public IReadOnlyList<string> GetClientHighlights(ClientConfigurationOptions config) =>
    [
        $"Dedicated Client Extension loaded: MaterioHQ.DashboardEnricher",
        $"Primary Engine: {config.Database.Provider} (Dapper Raw SQL + automated SQL migrations)",
        "Granular RBAC Permission Matrix & Dynamic Sidebar Menu synchronization enabled",
        "Explicit Dapper Audit Trail recording entity Before/After JSON diffs"
    ];
}

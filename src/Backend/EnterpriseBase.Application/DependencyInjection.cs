using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace EnterpriseBase.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IDispatcher, ServiceProviderDispatcher>();
        services.AddSingleton<IValidateOptions<ClientConfigurationOptions>, ClientConfigurationValidator>();
        return services;
    }
}

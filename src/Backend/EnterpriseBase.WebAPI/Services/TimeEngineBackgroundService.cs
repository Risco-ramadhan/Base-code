using EnterpriseBase.Application.Common.Settings;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Infrastructure.Persistence.Dapper;
using EnterpriseBase.Infrastructure.Services;
using Microsoft.Extensions.Options;

namespace EnterpriseBase.WebAPI.Services;

/// <summary>
/// Lightweight background worker that runs periodic idempotent HRIS Time maintenance
/// (monthly leave accrual check) when the HrisTime client module is enabled.
/// </summary>
public sealed class TimeEngineBackgroundService(
    IServiceScopeFactory scopeFactory,
    IOptions<ClientConfigurationOptions> clientOptions,
    ILogger<TimeEngineBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var config = clientOptions.Value;
        if (!config.Modules.TryGetValue(ClientModules.HrisTime, out var enabled) || !enabled)
            return;

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromHours(12));
        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var uow = scope.ServiceProvider.GetRequiredService<IDapperUnitOfWork>();
                var ledger = scope.ServiceProvider.GetRequiredService<LeaveLedgerService>();
                var now = DateTime.UtcNow;

                await using var tx = await uow.BeginTransactionAsync(ct: stoppingToken);
                var accrued = await ledger.RunMonthlyAccrualAsync(tx.Connection, tx.Transaction, now.Year, now.Month, "SYSTEM_SCHEDULER", stoppingToken);
                await tx.CommitAsync(stoppingToken);

                if (accrued > 0)
                    logger.LogInformation("TimeEngineBackgroundService posted {Count} idempotent leave accrual entries for {Year}-{Month:00}.", accrued, now.Year, now.Month);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "TimeEngineBackgroundService iteration failed; will retry on next interval.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}

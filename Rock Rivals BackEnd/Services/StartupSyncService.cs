using Rock_Rivals_BackEnd.Services.Interfaces;

namespace Rock_Rivals_BackEnd.Services;

public class StartupSyncService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<StartupSyncService> _logger;
    private readonly TimeSpan _syncInterval = TimeSpan.FromMinutes(5); // Sync every 5 minutes

    public StartupSyncService(IServiceProvider serviceProvider, ILogger<StartupSyncService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Background sync service starting...");
        
        // Wait for app to fully start
        await Task.Delay(5000, stoppingToken);
        
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                _logger.LogInformation("Running background sync...");
                
                // Create a scope to resolve scoped services
                using var scope = _serviceProvider.CreateScope();
                var syncService = scope.ServiceProvider.GetRequiredService<ICacheToDatabaseSyncService>();
                
                await syncService.SyncAllGameDataAsync();
                _logger.LogInformation("Background sync completed successfully");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during background sync");
            }
            
            // Wait for the next sync interval
            try
            {
                await Task.Delay(_syncInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                // Expected when cancellation is requested
                break;
            }
        }
        
        _logger.LogInformation("Background sync service stopping...");
    }
}

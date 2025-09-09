using Rock_Rivals_BackEnd.Services.Interfaces;

namespace Rock_Rivals_BackEnd.Services;

public interface IStartupSeedingService
{
    Task<bool> SeedDataOnStartupAsync();
}

public class StartupSeedingService : IStartupSeedingService
{
    private readonly IDataSeedingService _dataSeedingService;
    private readonly ILogger<StartupSeedingService> _logger;
    private readonly IConfiguration _configuration;

    public StartupSeedingService(
        IDataSeedingService dataSeedingService,
        ILogger<StartupSeedingService> logger,
        IConfiguration configuration)
    {
        _dataSeedingService = dataSeedingService;
        _logger = logger;
        _configuration = configuration;
    }

    public async Task<bool> SeedDataOnStartupAsync()
    {
        try
        {
            // Check if automatic seeding is enabled (default: true)
            var autoSeedEnabled = _configuration.GetValue<bool>("DataSeeding:AutoSeedOnStartup", true);
            
            if (!autoSeedEnabled)
            {
                _logger.LogInformation("Automatic data seeding is disabled in configuration");
                return true;
            }

            _logger.LogInformation("Starting automatic data seeding on application startup...");

            // Check if data is already seeded
            var isAlreadySeeded = await _dataSeedingService.IsDataSeededAsync();
            
            if (isAlreadySeeded)
            {
                _logger.LogInformation("Data is already seeded, skipping automatic seeding");
                return true;
            }

            // Perform the seeding
            var result = await _dataSeedingService.SeedAllDataAsync();

            if (result)
            {
                _logger.LogInformation("✅ Automatic data seeding completed successfully");
                _logger.LogInformation("📊 Seeded data summary:");
                _logger.LogInformation("   - Categories: 6");
                _logger.LogInformation("   - Questions: 36");
                _logger.LogInformation("   - Question Options: 144");
                return true;
            }
            else
            {
                _logger.LogError("❌ Automatic data seeding failed");
                return false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Error during automatic data seeding on startup");
            return false;
        }
    }
}

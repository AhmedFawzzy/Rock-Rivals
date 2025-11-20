using Rock_Rivals_BackEnd.Data;
using Rock_Rivals_BackEnd.Services.Interfaces;
using Microsoft.AspNetCore.SignalR;
using Rock_Rivals_BackEnd.Hubs;
using Rock_Rivals_BackEnd.Enums;

namespace Rock_Rivals_BackEnd.Services;

/// <summary>
/// Background service that monitors SignalR connections and detects dead/inactive connections.
/// This service runs periodically to check for players who haven't sent heartbeats and marks them as disconnected.
/// Also cleans up players who have been disconnected for too long (grace period expired).
/// </summary>
public class ConnectionMonitorService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ConnectionMonitorService> _logger;
    private readonly TimeSpan _checkInterval = TimeSpan.FromSeconds(30); // Check every 30 seconds
    private readonly TimeSpan _inactivityThreshold = TimeSpan.FromSeconds(20); // Consider inactive after 20 seconds
    private const int DISCONNECTED_GRACE_PERIOD_MINUTES = 5; // 5 minute grace period

    public ConnectionMonitorService(IServiceProvider serviceProvider, ILogger<ConnectionMonitorService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Connection monitor service starting...");
        
        // Wait for app to fully start
        await Task.Delay(5000, stoppingToken);
        
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using (var scope = _serviceProvider.CreateScope())
                {
                    var storage = scope.ServiceProvider.GetRequiredService<InMemoryStorage>();
                    var hubContext = scope.ServiceProvider.GetRequiredService<IHubContext<GameHub>>();
                    
                    // Check for inactive connections
                    await CheckInactiveConnectionsAsync();
                    
                    // Clean up players disconnected for too long
                    await CleanupDisconnectedPlayers(storage, hubContext);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during connection monitoring");
            }
            
            // Wait for the next check interval
            try
            {
                await Task.Delay(_checkInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                // Expected when cancellation is requested
                break;
            }
        }
        
        _logger.LogInformation("Connection monitor service stopping...");
    }

    private async Task CheckInactiveConnectionsAsync()
    {
        using var scope = _serviceProvider.CreateScope();
        var storage = scope.ServiceProvider.GetRequiredService<InMemoryStorage>();
        var gameStateService = scope.ServiceProvider.GetRequiredService<IGameStateService>();
        var hubContext = scope.ServiceProvider.GetRequiredService<IHubContext<GameHub>>();
        
        var now = DateTime.UtcNow;
        var inactiveThreshold = now - _inactivityThreshold;
        
        // Get all players with connection IDs
        var allPlayers = storage.GetAllPlayers()
            .Where(p => !string.IsNullOrEmpty(p.ConnectionId))
            .ToList();
        
        var inactivePlayers = allPlayers
            .Where(p => p.LastActivity < inactiveThreshold)
            .ToList();
        
        if (inactivePlayers.Any())
        {
            _logger.LogInformation($"Found {inactivePlayers.Count} inactive connection(s). Checking if connections are still alive...");
            
            foreach (var player in inactivePlayers)
            {
                try
                {
                    // Try to send a ping to the connection to see if it's still alive
                    // If the connection is dead, SignalR will throw an exception
                    await hubContext.Clients.Client(player.ConnectionId!).SendAsync("ConnectionCheck");
                    
                    // If we get here, the connection might still be alive but just not sending heartbeats
                    // Update last activity to give it more time
                    player.LastActivity = now;
                    storage.UpdatePlayer(player);
                    
                    _logger.LogDebug($"Connection {player.ConnectionId} for player {player.Name} responded to check");
                }
                catch (Exception ex)
                {
                    // Connection is likely dead - handle disconnection
                    _logger.LogWarning($"Connection {player.ConnectionId} for player {player.Name} appears to be dead. Exception: {ex.Message}");
                    
                    // Handle player disconnection
                    await gameStateService.HandlePlayerDisconnection(player.GameRoomId, player.Id);
                }
            }
        }
    }

    private async Task CleanupDisconnectedPlayers(InMemoryStorage storage, IHubContext<GameHub> hubContext)
    {
        var cutoffTime = DateTime.UtcNow.AddMinutes(-DISCONNECTED_GRACE_PERIOD_MINUTES);
        var allPlayers = storage.GetAllPlayers();
        
        var expiredPlayers = allPlayers.Where(p => 
            p.Status == PlayerStatus.Disconnected &&
            p.LastActivity < cutoffTime &&
            !string.IsNullOrEmpty(p.GameRoomId)).ToList();
        
        foreach (var player in expiredPlayers)
        {
            _logger.LogInformation($"Removing player {player.Name} - disconnected for over {DISCONNECTED_GRACE_PERIOD_MINUTES} minutes");
            
            var gameRoom = storage.GetGameRoom(player.GameRoomId);
            if (gameRoom != null)
            {
                gameRoom.Players.Remove(player);
                storage.UpdateGameRoom(gameRoom);
                
                // Notify remaining players
                await hubContext.Clients.Group(player.GameRoomId).SendAsync("PlayerLeft", player);
                
                _logger.LogInformation($"Player {player.Name} permanently removed from game {player.GameRoomId}");
            }
            
            storage.RemovePlayer(player.Id);
        }
    }
}


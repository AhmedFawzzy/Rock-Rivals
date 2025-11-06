# Test script for Cancel Game functionality
# This script demonstrates how to test the new CancelGame feature

Write-Host "🎮 Testing Cancel Game Functionality" -ForegroundColor Green

Write-Host "`n📋 Cancel Game Feature Overview:" -ForegroundColor Yellow
Write-Host "✓ Only game creators can cancel games" -ForegroundColor White
Write-Host "✓ Games can only be cancelled before they start (Waiting status)" -ForegroundColor White
Write-Host "✓ All players are notified when a game is cancelled" -ForegroundColor White
Write-Host "✓ Game is completely removed from memory storage" -ForegroundColor White
Write-Host "✓ All players are removed from the SignalR group" -ForegroundColor White
Write-Host "✓ Game cancellation is logged for audit purposes" -ForegroundColor White

Write-Host "`n🔧 How to Use:" -ForegroundColor Yellow
Write-Host "1. Create a game using CreateGame or CreateGameWithCategories" -ForegroundColor White
Write-Host "2. Other players can join the game" -ForegroundColor White
Write-Host "3. Creator calls CancelGame(gameCode) to cancel the game" -ForegroundColor White
Write-Host "4. All players receive 'GameCancelled' event" -ForegroundColor White

Write-Host "`n📡 SignalR Events:" -ForegroundColor Yellow
Write-Host "• To Cancel: connection.invoke('CancelGame', gameCode)" -ForegroundColor Cyan
Write-Host "• Event Received: 'GameCancelled' with cancellation details" -ForegroundColor Cyan
Write-Host "• Error Events: 'Error' if cancellation fails" -ForegroundColor Red

Write-Host "`n🚫 Restrictions:" -ForegroundColor Yellow
Write-Host "• Only the game creator can cancel" -ForegroundColor White
Write-Host "• Games must be in 'Waiting' status (not started or ended)" -ForegroundColor White
Write-Host "• Player must be connected and found in the game" -ForegroundColor White

Write-Host "`n📊 GameCancelled Event Data:" -ForegroundColor Yellow
Write-Host @"
{
  "GameCode": "ABC123",
  "GameName": "My Game",
  "CancelledBy": "Creator Name",
  "Reason": "Game cancelled by creator",
  "Timestamp": "2024-01-01T12:00:00Z"
}
"@ -ForegroundColor Cyan

Write-Host "`n🔍 Error Scenarios:" -ForegroundColor Yellow
Write-Host "• 'Player not found' - Connection ID not associated with a player" -ForegroundColor Red
Write-Host "• 'Game not found' - Invalid game code" -ForegroundColor Red
Write-Host "• 'Only the game creator can cancel the game' - Non-creator trying to cancel" -ForegroundColor Red
Write-Host "• 'Cannot cancel a game that has already started or ended' - Wrong game status" -ForegroundColor Red

Write-Host "`n📝 Logging:" -ForegroundColor Yellow
Write-Host "Game cancellations are logged with the following information:" -ForegroundColor White
Write-Host "• Who cancelled the game (ID, name, creator status)" -ForegroundColor Gray
Write-Host "• When it was cancelled" -ForegroundColor Gray
Write-Host "• Game duration before cancellation" -ForegroundColor Gray
Write-Host "• Number of players in the game" -ForegroundColor Gray
Write-Host "• Game status and selected categories" -ForegroundColor Gray

Write-Host "`n🎯 Frontend Integration Example:" -ForegroundColor Yellow
Write-Host @"
// JavaScript/TypeScript example
connection.invoke('CancelGame', gameCode)
  .catch(err => console.error('Failed to cancel game:', err));

// Listen for cancellation event
connection.on('GameCancelled', (data) => {
  alert(`Game ${data.GameCode} was cancelled by ${data.CancelledBy}`);
  // Redirect to lobby or show appropriate UI
});

// Listen for errors
connection.on('Error', (message) => {
  console.error('Cancel game error:', message);
});
"@ -ForegroundColor Cyan

Write-Host "`n✅ Testing Checklist:" -ForegroundColor Green
Write-Host "□ Create a game as creator" -ForegroundColor White
Write-Host "□ Have other players join" -ForegroundColor White
Write-Host "□ Creator cancels game successfully" -ForegroundColor White
Write-Host "□ All players receive GameCancelled event" -ForegroundColor White
Write-Host "□ Try cancelling as non-creator (should fail)" -ForegroundColor White
Write-Host "□ Try cancelling after game starts (should fail)" -ForegroundColor White
Write-Host "□ Verify game is removed from storage" -ForegroundColor White
Write-Host "□ Check logs for cancellation record" -ForegroundColor White

Write-Host "`nCancel Game functionality is ready for testing! 🚀" -ForegroundColor Green

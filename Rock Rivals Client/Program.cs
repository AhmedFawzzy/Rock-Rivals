using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Rock_Rivals_Client;
using Rock_Rivals_Client.Services;
using Rock_Rivals_Client.Models;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// Configure HTTP client for API calls
builder.Services.AddScoped(sp =>
{
    var client = new HttpClient { BaseAddress = new Uri("https://b458ce9695c3.ngrok-free.app/") };
    // Add ngrok bypass header to skip the warning page
    client.DefaultRequestHeaders.Add("ngrok-skip-browser-warning", "true");
    return client;
});

// Register authentication services
builder.Services.AddScoped<ILocalStorageService, LocalStorageService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<GoogleAuthService>();

// Register GameHub service for SignalR communication
builder.Services.AddScoped<GameHubService>();

// Register ReconnectionService for checking active games
builder.Services.AddScoped<ReconnectionService>();

// Register GameApiService for API calls
builder.Services.AddScoped<GameApiService>();

await builder.Build().RunAsync();


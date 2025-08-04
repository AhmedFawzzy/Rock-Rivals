using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Rock_Rivals_Client;
using Rock_Rivals_Client.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// Configure HTTP client for API calls
builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri("https://gameback.runasp.net/") });

// Register GameHub service for SignalR communication
builder.Services.AddScoped<GameHubService>();

await builder.Build().RunAsync();

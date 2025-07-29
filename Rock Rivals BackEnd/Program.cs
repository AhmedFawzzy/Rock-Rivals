using Rock_Rivals_BackEnd.Data;
using Rock_Rivals_BackEnd.Hubs;
using Rock_Rivals_BackEnd.Services;
using Rock_Rivals_BackEnd.Services.Interfaces;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Add SignalR
builder.Services.AddSignalR();

// Configure CORS for client communication
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowBlazorClient", policy =>
    {
        policy.WithOrigins("https://localhost:7139", "http://localhost:5086", "https://localhost:7298", "http://localhost:5298") // Blazor client URLs
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

// Register services
builder.Services.AddSingleton<InMemoryStorage>();
builder.Services.AddScoped<IQuestionService, QuestionService>();
builder.Services.AddScoped<IPlayerService, PlayerService>();
builder.Services.AddScoped<IGameService, GameService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// Enable CORS
app.UseCors("AllowBlazorClient");

// Map controllers and SignalR hub
app.MapControllers();
app.MapHub<GameHub>("/gamehub");

// Default endpoint
app.MapGet("/", () => "Rock Rivals API is running!")
.WithName("GetRoot")
.WithOpenApi();

// Test endpoint for SignalR connection
app.MapGet("/test", () => "SignalR test endpoint is working!")
.WithName("TestSignalR")
.WithOpenApi();

app.Run();

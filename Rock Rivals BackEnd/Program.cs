using Rock_Rivals_BackEnd.Hubs;
using Rock_Rivals_BackEnd.Services;
using Rock_Rivals_BackEnd.Services.Interfaces;
using Rock_Rivals_BackEnd.Filters;
using Rock_Rivals_BackEnd.Middleware;
using Rock_Rivals_BackEnd.Models.Identity;
using Rock_Rivals_BackEnd.Stores;
using Rock_Rivals_BackEnd.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using Hangfire;
using Hangfire.SqlServer;
using Microsoft.AspNetCore.SignalR;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Add Identity with custom stores (no EF Core)
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    // Password settings
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = true;
    options.Password.RequiredLength = 6;
    options.Password.RequiredUniqueChars = 1;

    // Lockout settings
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.AllowedForNewUsers = true;

    // User settings
    options.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@+";
    options.User.RequireUniqueEmail = true;
})
.AddUserStore<CustomUserStore>()
.AddRoleStore<CustomRoleStore>()
.AddDefaultTokenProviders();

// Configure JWT Authentication
var jwtSettings = builder.Configuration.GetSection("Jwt");
var key = Encoding.ASCII.GetBytes(jwtSettings["Key"]!);

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false;
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(key),
        ValidateIssuer = true,
        ValidIssuer = jwtSettings["Issuer"],
        ValidateAudience = true,
        ValidAudience = jwtSettings["Audience"],
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero
    };

    // Configure SignalR JWT authentication
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var accessToken = context.Request.Query["access_token"];
            var path = context.HttpContext.Request.Path;
            if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/gamehub"))
            {
                context.Token = accessToken;
            }
            return Task.CompletedTask;
        }
    };
})
.AddGoogle(options =>
{
    options.ClientId = builder.Configuration["GoogleClientId"]!;
    options.ClientSecret = builder.Configuration["GoogleClientSecret"]!;
    options.CallbackPath = builder.Configuration["GoogleCallbackUrl"]!;
    options.Scope.Add("email");
    options.Scope.Add("profile");
});

// Register SignalR logging filter first (required for DI)
builder.Services.AddSingleton<SignalRLoggingFilter>();

// Add SignalR with connection timeout and keep-alive configuration
builder.Services.AddSignalR(options =>
{
    // Enable detailed error messages
    options.EnableDetailedErrors = true;
    
    // Configure keep-alive interval (server sends ping to clients)
    // Default is 15 seconds, reducing to 5 seconds for faster detection
    options.KeepAliveInterval = TimeSpan.FromSeconds(60);
    
    // Configure client timeout interval (how long server waits for client response)
    // Default is 30 seconds, reducing to 10 seconds for faster detection
    options.ClientTimeoutInterval = TimeSpan.FromSeconds(15);
    
    // Configure handshake timeout (time to establish connection)
    options.HandshakeTimeout = TimeSpan.FromSeconds(30);
    
    // Maximum message size (32KB default, keeping it)
    options.MaximumReceiveMessageSize = 128 * 1024;
    
    // Add the logging filter globally to all hubs
    options.AddFilter<SignalRLoggingFilter>();
});

// Configure CORS for client communication
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowBlazorClient", policy =>
    {
        policy.SetIsOriginAllowed(_ => true)   // Allow all origins
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

// Register services
builder.Services.AddSingleton<InMemoryStorage>();
builder.Services.AddScoped<IGameService, GameService>();
builder.Services.AddScoped<IPlayerService, PlayerService>();
builder.Services.AddScoped<IQuestionService, QuestionService>();
builder.Services.AddScoped<IValidationService, ValidationService>();
builder.Services.AddScoped<IGameStateService, GameStateService>();
builder.Services.AddScoped<IAuthService, AuthService>();

// Register database services
builder.Services.AddScoped<IDatabaseService, DatabaseService>();
builder.Services.AddScoped<IRockRivalsService, RockRivalsService>();
builder.Services.AddScoped<ICacheToDatabaseSyncService, CacheToDatabaseSyncService>();
builder.Services.AddSingleton<IGameStateMappingService, GameStateMappingService>();
builder.Services.AddSingleton<ITimerMappingService, TimerMappingService>();

// Register game re-hydration service
builder.Services.AddScoped<IGameRehydrationService, GameRehydrationService>();

// Register game state logger
builder.Services.AddSingleton<IGameStateLogger, GameStateLogger>();

// Register comprehensive application logger
builder.Services.AddSingleton<IApplicationLogger, ApplicationLogger>();

// Register minimal logger for concise logging
builder.Services.AddSingleton<IMinimalLogger, MinimalLogger>();

// Register startup sync service
builder.Services.AddHostedService<StartupSyncService>();

// Register connection monitor service to detect dead connections
builder.Services.AddHostedService<ConnectionMonitorService>();

// Configure Hangfire
builder.Services.AddHangfire(configuration => configuration
    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UseSqlServerStorage(builder.Configuration.GetConnectionString("DefaultConnection"), new SqlServerStorageOptions
    {
        CommandBatchMaxTimeout = TimeSpan.FromMinutes(5),
        SlidingInvisibilityTimeout = TimeSpan.FromMinutes(5),
        QueuePollInterval = TimeSpan.Zero,
        UseRecommendedIsolationLevel = true,
        DisableGlobalLocks = true
    }));

// Add the processing server as IHostedService
builder.Services.AddHangfireServer();

var app = builder.Build();

// Startup sync is handled by StartupSyncService hosted service

// Configure the HTTP request pipeline.
//if (app.Environment.IsDevelopment())
//{
    app.UseSwagger();
    app.UseSwaggerUI();
//}

app.UseHttpsRedirection();

// Add logging middleware (must be early in pipeline)
app.UseMiddleware<LoggingMiddleware>();

// Enable CORS
app.UseCors("AllowBlazorClient");

// Enable static files serving
app.UseStaticFiles();

// Enable Authentication & Authorization
app.UseAuthentication();
app.UseAuthorization();

// Configure Hangfire Dashboard
app.UseHangfireDashboard("/hangfire", new DashboardOptions
{
    Authorization = new[] { new HangfireAuthorizationFilter() }
});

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

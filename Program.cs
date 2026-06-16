using System.Text;
using Hangfire;
using Hangfire.PostgreSql;
using JobsApi.Data;
using JobsApi.Jobs;
using JobsApi.Middleware;
using JobsApi.Repositories;
using JobsApi.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// Exception handling
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// Entity Framework + PostgreSQL
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrEmpty(connectionString))
    throw new InvalidOperationException("ConnectionStrings:DefaultConnection is missing.");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString));

// JWT Authentication (for Hangfire dashboard access)
var jwtSecret = builder.Configuration["Jwt:SecretKey"];
var jwtIssuer = builder.Configuration["Jwt:Issuer"];
var jwtAudience = builder.Configuration["Jwt:Audience"];

if (string.IsNullOrEmpty(jwtSecret))
    throw new InvalidOperationException("Jwt:SecretKey configuration is missing.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddAuthorization();

// Hangfire
builder.Services.AddHangfire(config =>
    config.UsePostgreSqlStorage(options =>
        options.UseNpgsqlConnection(connectionString)));

builder.Services.AddHangfireServer();

// Repositories
builder.Services.AddScoped<IUsageDataRepository, UsageDataRepository>();
builder.Services.AddScoped<ISettingsReadRepository, SettingsReadRepository>();

// Services
builder.Services.AddScoped<S3ClientFactory>();
builder.Services.AddScoped<UsageDataParser>();
builder.Services.AddScoped<SyncUsageDataJob>();
builder.Services.AddScoped<SeedDevelopmentDataJob>();

// CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

var app = builder.Build();

// Pipeline
app.UseExceptionHandler();

app.UseCors("AllowFrontend");

app.UseAuthentication();
app.UseAuthorization();

// Hangfire Dashboard (accessible at /hangfire)
app.UseHangfireDashboard("/hangfire", new DashboardOptions
{
    DashboardTitle = "Kiro Jobs Dashboard",
    // In production, add authorization filter here
    Authorization = [new Hangfire.Dashboard.LocalRequestsOnlyAuthorizationFilter()]
});

// Register recurring job: sync usage data every hour
RecurringJob.AddOrUpdate<SyncUsageDataJob>(
    "sync-usage-data",
    job => job.ExecuteAsync(),
    Cron.Hourly);

// Development seed job: manual trigger only (cron set to never fire)
RecurringJob.AddOrUpdate<SeedDevelopmentDataJob>(
    "seed-development-data",
    job => job.ExecuteAsync(),
    "0 0 31 2 *"); // Feb 31 = never runs automatically

// Ensure usage tables exist
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await context.Database.ExecuteSqlRawAsync("""
        CREATE TABLE IF NOT EXISTS usage_data (
            "Id" uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            "Date" date NOT NULL,
            "UserId" varchar(100) NOT NULL,
            "ClientType" varchar(50) NOT NULL,
            "ChatConversations" integer NOT NULL DEFAULT 0,
            "CreditsUsed" double precision NOT NULL DEFAULT 0,
            "OverageCap" double precision NOT NULL DEFAULT 0,
            "OverageCreditsUsed" double precision NOT NULL DEFAULT 0,
            "OverageEnabled" boolean NOT NULL DEFAULT false,
            "ProfileId" varchar(100) NOT NULL,
            "SubscriptionTier" varchar(50) NOT NULL,
            "TotalMessages" integer NOT NULL DEFAULT 0,
            "CachedAt" timestamp with time zone NOT NULL DEFAULT now()
        );

        CREATE INDEX IF NOT EXISTS "IX_usage_data_Date" ON usage_data ("Date");
        CREATE INDEX IF NOT EXISTS "IX_usage_data_Date_UserId" ON usage_data ("Date", "UserId");

        CREATE TABLE IF NOT EXISTS usage_cache_metadata (
            "Date" date PRIMARY KEY,
            "RecordCount" integer NOT NULL DEFAULT 0,
            "CachedAt" timestamp with time zone NOT NULL DEFAULT now()
        );
    """);
}

app.Run();

public partial class Program { }

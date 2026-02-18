using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using Serilog.Events;
using StripeApp.Middleware;
using StripeIntegration.Infrastructure;
using StripeIntegration.Infrastructure.Persistence;

// ──────────────────────────────────────────────
// Serilog bootstrap — structured JSON logging
// ──────────────────────────────────────────────
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "StripeIntegration")
    .WriteTo.Console(outputTemplate:
        "[{Timestamp:HH:mm:ss} {Level:u3}] {CorrelationId} | {Message:lj}{NewLine}{Exception}")
    .WriteTo.File("logs/stripe-integration-.log",
        rollingInterval: RollingInterval.Day,
        outputTemplate:
            "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] [{CorrelationId}] {SourceContext} | {Message:lj}{NewLine}{Exception}")
    .CreateLogger();

try
{
    Log.Information("Starting StripeIntegration API");

    var builder = WebApplication.CreateBuilder(args);
    builder.Host.UseSerilog();

    // ──────────────────────────────────────────────
    // Configuration validation
    // ──────────────────────────────────────────────
    var config = builder.Configuration;
    ValidateConfiguration(config);

    // ──────────────────────────────────────────────
    // Service registration
    // ──────────────────────────────────────────────
    builder.Services.AddControllers();
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(options =>
    {
        options.SwaggerDoc("v1", new() { Title = "Stripe Integration API", Version = "v1" });
        options.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
        {
            Description = "JWT Authorization header. Example: \"Bearer {token}\"",
            Name = "Authorization",
            In = Microsoft.OpenApi.Models.ParameterLocation.Header,
            Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
            Scheme = "Bearer"
        });
        options.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
        {
            {
                new Microsoft.OpenApi.Models.OpenApiSecurityScheme
                {
                    Reference = new Microsoft.OpenApi.Models.OpenApiReference
                    {
                        Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                        Id = "Bearer"
                    }
                },
                Array.Empty<string>()
            }
        });
    });

    // ── JWT Authentication ──
    var jwtSecret = config["Jwt:Secret"]!;
    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = config["Jwt:Issuer"] ?? "StripeIntegration",
                ValidAudience = config["Jwt:Audience"] ?? "StripeIntegration",
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
                ClockSkew = TimeSpan.FromMinutes(1)
            };
        });
    builder.Services.AddAuthorization();

    // ── Infrastructure + Application services (clean architecture DI) ──
    builder.Services.AddInfrastructure(config);

    var app = builder.Build();

    // ──────────────────────────────────────────────
    // Database migration (auto-create for demo)
    // ──────────────────────────────────────────────
    using (var scope = app.Services.CreateScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.EnsureCreatedAsync();
        Log.Information("Database initialized at {ConnectionString}",
            config.GetConnectionString("DefaultConnection") ?? "stripe_integration.db");
    }

    // ──────────────────────────────────────────────
    // Middleware pipeline (order matters!)
    // ──────────────────────────────────────────────
    app.UseMiddleware<CorrelationIdMiddleware>();
    app.UseMiddleware<GlobalExceptionHandlerMiddleware>();
    app.UseMiddleware<RequestLoggingMiddleware>();

    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();
        app.UseSwaggerUI();
    }

    app.UseAuthentication();
    app.UseAuthorization();
    app.MapControllers();

    // ── Health check endpoint ──
    app.MapGet("/", () => Results.Ok(new
    {
        service = "StripeIntegration API",
        version = "1.0.0",
        status = "healthy",
        environment = app.Environment.EnvironmentName,
        timestamp = DateTime.UtcNow
    }));

    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}

static void ValidateConfiguration(IConfiguration config)
{
    var required = new[]
    {
        "Stripe:SecretKey",
        "Stripe:WebhookSecret",
        "Jwt:Secret"
    };

    var missing = required.Where(key => string.IsNullOrWhiteSpace(config[key])).ToList();
    if (missing.Count != 0)
    {
        throw new InvalidOperationException(
            $"Missing required configuration: {string.Join(", ", missing)}. " +
            "Set these in appsettings.json, environment variables, or user secrets.");
    }
}

using Microsoft.EntityFrameworkCore;
using Infrastructure.Persistence;
using Infrastructure.Redis;
using Infrastructure.AI;
using Infrastructure.Services;
using Core.Interfaces;
using Planning.Services;
using StackExchange.Redis;
using Serilog;
using Serilog.Events;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using OpenTelemetry.Metrics;
using Api.Middleware;

// Configure Serilog
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .Enrich.WithMachineName()
    .Enrich.WithThreadId()
    .Enrich.WithProperty("Application", "AgenticResearchPipeline.Api")
    .WriteTo.Console(
        outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}")
    .WriteTo.File(
        path: "logs/api-.log",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 7,
        outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}")
    .CreateLogger();

try
{
    Log.Information("Starting Agentic Research Pipeline API...");

    var builder = WebApplication.CreateBuilder(args);

    // Use Serilog for logging
    builder.Host.UseSerilog();

    // Configure OpenTelemetry
    var serviceName = "AgenticResearchPipeline.Api";
    var serviceVersion = "1.0.0";

    builder.Services.AddOpenTelemetry()
        .ConfigureResource(resource => resource
            .AddService(serviceName: serviceName, serviceVersion: serviceVersion)
            .AddAttributes(new Dictionary<string, object>
            {
                ["deployment.environment"] = builder.Environment.EnvironmentName,
                ["host.name"] = Environment.MachineName
            }))
        .WithTracing(tracing => tracing
            .AddAspNetCoreInstrumentation(options =>
            {
                options.RecordException = true;
                options.EnrichWithHttpRequest = (activity, request) =>
                {
                    activity.SetTag("http.request.path", request.Path);
                    activity.SetTag("http.request.method", request.Method);
                };
            })
            .AddHttpClientInstrumentation(options =>
            {
                options.RecordException = true;
                options.EnrichWithHttpRequestMessage = (activity, request) =>
                {
                    activity.SetTag("http.url", request.RequestUri?.ToString());
                };
            })
            .AddSource("AgenticResearchPipeline.*")
            .AddOtlpExporter(options =>
            {
                // Export to Jaeger (running on localhost:4317)
                options.Endpoint = new Uri("http://localhost:4317");
            }))
        .WithMetrics(metrics => metrics
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation()
            .AddMeter("AgenticResearchPipeline.*")
            .AddPrometheusExporter());

    Log.Information("OpenTelemetry configured with service: {ServiceName}, exporting to Jaeger at http://localhost:4317", serviceName);

// Add services to the container
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "Agentic Research Pipeline API",
        Version = "v1",
        Description = "Production-grade AI research task orchestration system",
        Contact = new Microsoft.OpenApi.Models.OpenApiContact
        {
            Name = "Agentic Research Pipeline",
            Url = new Uri("https://github.com/yourusername/agentic-research-pipeline")
        }
    });
});

// Configure PostgreSQL
var connectionString = builder.Configuration.GetConnectionString("PostgreSQL") 
    ?? "Host=localhost;Database=research_pipeline;Username=postgres;Password=postgres";

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString, npgsqlOptions =>
    {
        npgsqlOptions.EnableRetryOnFailure(
            maxRetryCount: 3,
            maxRetryDelay: TimeSpan.FromSeconds(5),
            errorCodesToAdd: null
        );
    })
);

// Configure Redis
var redisConnectionString = builder.Configuration.GetConnectionString("Redis") 
    ?? "localhost:6379";

builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
{
    var configuration = ConfigurationOptions.Parse(redisConnectionString);
    configuration.AbortOnConnectFail = false;
    configuration.ConnectRetry = 3;
    configuration.ConnectTimeout = 5000;
    return ConnectionMultiplexer.Connect(configuration);
});

// Register Tenant Context (Multi-tenancy support)
builder.Services.AddScoped<ITenantContext, Infrastructure.Services.TenantContext>();

    // Register repositories
    builder.Services.AddScoped<ITaskRepository, TaskRepository>();
    builder.Services.AddScoped<ISubtaskRepository, SubtaskRepository>();
    builder.Services.AddScoped<IOutboxRepository, OutboxRepository>();
    builder.Services.AddScoped<IDeadLetterRepository, DeadLetterRepository>();

// Register Redis producer
builder.Services.AddScoped<IRedisStreamProducer, RedisStreamProducer>();

// Configure Ollama
var ollamaBaseUrl = builder.Configuration["Ollama:BaseUrl"] ?? "http://localhost:11434";
var ollamaModel = builder.Configuration["Ollama:Model"] ?? "llama3.2:1b";

builder.Services.AddHttpClient();
builder.Services.AddSingleton<IOllamaClient>(sp =>
{
    var httpClientFactory = sp.GetRequiredService<IHttpClientFactory>();
    var httpClient = httpClientFactory.CreateClient();
    var logger = sp.GetRequiredService<ILogger<OllamaClient>>();
    return new OllamaClient(httpClient, logger, ollamaBaseUrl, ollamaModel);
});

// Register background services
builder.Services.AddHostedService<OutboxProcessor>();
builder.Services.AddHostedService<PlanningEngine>();

// Add health checks
builder.Services.AddHealthChecks()
    .AddNpgSql(connectionString, name: "postgresql")
    .AddRedis(redisConnectionString, name: "redis");

// Add CORS for development
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Agentic Research Pipeline API v1");
        options.RoutePrefix = string.Empty; // Swagger UI at root
    });
}

    app.UseCors("AllowAll");
    
    // Tenant context middleware (MUST be before UseAuthorization and MapControllers)
    app.UseTenantContext();
    
    app.UseHttpsRedirection();
    app.UseAuthorization();
    app.MapControllers();

    // Prometheus metrics endpoint
    app.UseOpenTelemetryPrometheusScrapingEndpoint();

    // Health check endpoint
    app.MapHealthChecks("/health");

    // Welcome endpoint
    app.MapGet("/", () => new
    {
        service = "Agentic Research Pipeline",
        version = "1.0.0",
        status = "running",
        endpoints = new
        {
            swagger = "/swagger",
            health = "/health",
            metrics = "/metrics",
            tasks = "/api/tasks"
        }
    });

    // Log startup information
    Log.Information("Agentic Research Pipeline API ready");
    Log.Information("PostgreSQL: {ConnectionString}", connectionString.Replace("Password=postgres", "Password=***"));
    Log.Information("Redis: {RedisConnection}", redisConnectionString);
    Log.Information("Ollama: {OllamaUrl} (Model: {OllamaModel})", ollamaBaseUrl, ollamaModel);
    Log.Information("Swagger UI: http://localhost:5133");

    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application startup failed");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

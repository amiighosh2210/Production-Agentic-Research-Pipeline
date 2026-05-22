using Core.Interfaces;
using Infrastructure.AI;
using Infrastructure.Persistence;
using Infrastructure.Redis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using Workers.Services;
using Workers.Tools.Data;
using Workers.Tools.Reasoning;
using Workers.Tools.Formatting;
using Serilog;
using Serilog.Events;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

// Configure Serilog
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .Enrich.WithMachineName()
    .Enrich.WithThreadId()
    .Enrich.WithProperty("Application", "AgenticResearchPipeline.Workers")
    .WriteTo.Console(
        outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}")
    .WriteTo.File(
        path: "logs/workers-.log",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 7,
        outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}")
    .CreateLogger();

try
{
    Log.Information("Starting Agentic Research Pipeline Workers...");

    var builder = Host.CreateApplicationBuilder(args);
    
    // Use Serilog for logging
    builder.Services.AddSerilog();

    // Configure OpenTelemetry
    var serviceName = "AgenticResearchPipeline.Workers";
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
            .AddHttpClientInstrumentation(options =>
            {
                options.RecordException = true;
            })
            .AddSource("AgenticResearchPipeline.*")
            .AddOtlpExporter(options =>
            {
                options.Endpoint = new Uri("http://localhost:4317");
            }));

    Log.Information("OpenTelemetry configured with service: {ServiceName}, exporting to Jaeger at http://localhost:4317", serviceName);

// Configuration
var configuration = builder.Configuration;
var postgresConnection = configuration.GetConnectionString("PostgreSQL") 
    ?? "Host=localhost;Database=research_pipeline;Username=postgres;Password=postgres";
var redisConnection = configuration.GetConnectionString("Redis") 
    ?? "localhost:6379";
var ollamaBaseUrl = configuration["Ollama:BaseUrl"] ?? "http://localhost:11434";
    var ollamaModel = configuration["Ollama:Model"] ?? "llama3.2:3b";

    Log.Information("Configuration loaded");
    Log.Information("PostgreSQL: {ConnectionString}", postgresConnection.Replace("Password=postgres", "Password=***"));
    Log.Information("Redis: {RedisConnection}", redisConnection);
    Log.Information("Ollama: {OllamaUrl} (Model: {OllamaModel})", ollamaBaseUrl, ollamaModel);

// Database
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(postgresConnection));

// Redis
var redis = ConnectionMultiplexer.Connect(redisConnection);
builder.Services.AddSingleton<IConnectionMultiplexer>(redis);
builder.Services.AddSingleton<IRedisStreamProducer, RedisStreamProducer>();

    // Repositories
    builder.Services.AddScoped<ITaskRepository, TaskRepository>();
    builder.Services.AddScoped<ISubtaskRepository, SubtaskRepository>();
    builder.Services.AddScoped<IOutboxRepository, OutboxRepository>();
    builder.Services.AddScoped<IDeadLetterRepository, DeadLetterRepository>();

// HTTP Client Factory
builder.Services.AddHttpClient();

// Ollama Client
builder.Services.AddSingleton<IOllamaClient>(sp =>
{
    var httpClientFactory = sp.GetRequiredService<IHttpClientFactory>();
    var httpClient = httpClientFactory.CreateClient();
    var logger = sp.GetRequiredService<ILogger<OllamaClient>>();
    return new OllamaClient(httpClient, logger, ollamaBaseUrl, ollamaModel);
});

// Tool Factory
builder.Services.AddSingleton<IToolFactory, ToolFactory>();

// Register all tools
builder.Services.AddTransient<WebScrapeTool>();
builder.Services.AddTransient<ApiCallTool>();
builder.Services.AddTransient<FileReadTool>();
builder.Services.AddTransient<AnalyzeTool>();
builder.Services.AddTransient<SummarizeTool>();
builder.Services.AddTransient<CompareTool>();
builder.Services.AddTransient<FormatMarkdownTool>();
builder.Services.AddTransient<FormatJsonTool>();
builder.Services.AddTransient<CreateReportTool>();

    // Background Services
    builder.Services.AddHostedService<SubtaskWorker>();

    // Build and run
    var host = builder.Build();

    Log.Information("Workers application ready. Listening for subtask events...");
    await host.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Workers application failed to start");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

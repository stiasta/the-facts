using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;
using TheFacts.McpServer.Services;
using TheFacts.McpServer.Tools;

void ConfigureServices(IServiceCollection services, IConfiguration configuration)
{
    services.AddHttpClient<GitHubFactsRepository>();
    services.AddSingleton<IFactsRepository>(serviceProvider =>
    {
        var repositoryUrl = configuration["FACTS_REPOSITORY_URL"];
        if (!string.IsNullOrWhiteSpace(repositoryUrl))
        {
            return serviceProvider.GetRequiredService<GitHubFactsRepository>();
        }

        return new LocalFactsRepository(Path.Combine(AppContext.BaseDirectory, "facts"));
    });
    services.AddSingleton<FactService>();
}

var useHttpTransport = string.Equals(
    Environment.GetEnvironmentVariable("MCP_TRANSPORT"),
    "http",
    StringComparison.OrdinalIgnoreCase);

if (useHttpTransport)
{
    var builder = WebApplication.CreateBuilder(args);
    builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
    ConfigureServices(builder.Services, builder.Configuration);
    var allowedOrigins = builder.Configuration["CORS_ALLOWED_ORIGINS"]?
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        ?? [];
    if (allowedOrigins.Length == 0)
    {
        throw new InvalidOperationException(
            "CORS_ALLOWED_ORIGINS must contain at least one allowed browser origin when HTTP transport is enabled.");
    }

    builder.Services.AddCors(options => options.AddPolicy("github-pages", policy => policy
        .WithOrigins(allowedOrigins)
        .WithMethods("GET", "POST", "DELETE", "OPTIONS")
        .WithHeaders("Accept", "Content-Type", "Last-Event-ID", "Mcp-Protocol-Version", "Mcp-Session-Id")
        .WithExposedHeaders("Mcp-Protocol-Version", "Mcp-Session-Id")));
    builder.Services.AddMcpServer()
        .WithHttpTransport()
        .WithTools<FactTools>();

    var app = builder.Build();
    app.UseCors("github-pages");
    app.MapMcp("/mcp");
    await app.RunAsync();
}
else
{
    var builder = Host.CreateApplicationBuilder(args);
    builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
    ConfigureServices(builder.Services, builder.Configuration);
    builder.Services.AddMcpServer()
        .WithStdioServerTransport()
        .WithTools<FactTools>();

    await builder.Build().RunAsync();
}

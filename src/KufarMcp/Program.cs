using KufarMcp.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

// CLI commands run once and exit; anything else starts the MCP server on stdio.
if (args.Length > 0 && Cli.IsCommand(args[0]))
    return await Cli.RunAsync(args);

var builder = Host.CreateApplicationBuilder(args);

// stdout is the MCP channel, so all logs must go to stderr.
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

builder.Services.AddSingleton<SessionStore>();
builder.Services.AddSingleton<KufarApi>();
builder.Services.AddSingleton<BrowserAutomation>();
builder.Services.AddSingleton<CategoryCatalog>();

builder.Services
    .AddMcpServer(o => o.ServerInfo = new() { Name = "kufar-mcp", Version = "0.1.0" })
    .WithStdioServerTransport()
    .WithToolsFromAssembly();

await builder.Build().RunAsync();
return 0;

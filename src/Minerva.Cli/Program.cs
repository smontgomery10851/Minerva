using System.CommandLine;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Minerva.Cli.Commands;
using Minerva.Core.DTOs;
using Minerva.Core.Interfaces;
using Minerva.Data;
using Minerva.Data.Repositories;
using Minerva.Git;
using Minerva.ClickUp;
using Minerva.Slack;
using Minerva.Mens;
using Serilog;

var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: true)
    .AddJsonFile($"appsettings.{Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production"}.json", optional: true)
    .AddEnvironmentVariables("MINERVA_")
    .Build();

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
    .WriteTo.File(
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Minerva", "logs", "cli-.log"),
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 14)
    .CreateLogger();

var settings = config.Get<AppSettings>() ?? new AppSettings();
var dbPath = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "Minerva", "minerva.db");

Directory.CreateDirectory(Path.GetDirectoryName(dbPath)!);

var services = new ServiceCollection()
    .AddLogging(lb => lb.AddSerilog(Log.Logger, dispose: true))
    .AddSingleton(settings)
    .AddSingleton(sp => new DatabaseConnection(dbPath, sp.GetRequiredService<ILogger<DatabaseConnection>>()))
    .AddMinervaGit()
    .AddScoped<IRepositoryStore, RepositoryStore>()
    .AddScoped<IAuditLogService, AuditLogRepository>()
    .AddScoped<INotificationService, NotificationRepository>()
    .AddScoped<IClickUpService, NullClickUpService>()
    .AddScoped<ISlackService, NullSlackService>()
    .AddScoped<IMensService, NullMensService>()
    .BuildServiceProvider();

var root = new RootCommand("Minerva — Goddess of a Thousand Works");
root.AddCommand(GitCommands.Build(services));

return await root.InvokeAsync(args);

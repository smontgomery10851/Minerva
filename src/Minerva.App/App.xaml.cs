using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Minerva.App.Services;
using Minerva.App.ViewModels;
using Minerva.ClickUp;
using Minerva.Core.DTOs;
using Minerva.Core.Interfaces;
using Minerva.Data;
using Minerva.Data.Repositories;
using Minerva.Git;
using Minerva.Mens;
using Minerva.Slack;
using System.Text.Json;
using Serilog;
using System.IO;
using System.Windows;

namespace Minerva.App;

public partial class App : Application
{
    private IServiceProvider _services = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddEnvironmentVariables("MINERVA_")
            .Build();

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Minerva", "logs", "app-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14)
            .CreateLogger();

        var settings = config.Get<AppSettings>() ?? new AppSettings();
        var dbPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Minerva", "minerva.db");

        Directory.CreateDirectory(Path.GetDirectoryName(dbPath)!);

        var sc = new ServiceCollection()
            .AddLogging(lb => lb.AddSerilog(Log.Logger, dispose: true))
            .AddSingleton(settings)
            .AddSingleton(sp => new DatabaseConnection(dbPath, sp.GetRequiredService<ILogger<DatabaseConnection>>()))
            .AddMinervaGit()
            .AddScoped<IRepositoryStore, RepositoryStore>()
            .AddScoped<IAuditLogService, AuditLogRepository>()
            .AddScoped<INotificationService, NotificationRepository>()
            .AddScoped<IPullRequestStore, PullRequestStore>()
            .AddMinervaClickUp()
            .AddMinervaSlack()
            .AddMinervaAi()
            .AddSingleton<ISulisService, SulisService>()
            .AddSingleton<IAegisService, AegisService>()
            .AddSingleton<ITrayService, TrayService>()
            .AddTransient<StandupService>()
            .AddTransient<PrDiffService>()
            .AddTransient<ReorientationService>()
            .AddSingleton<ReviewNudgeService>()
            .AddSingleton<WatchdogService>()
            // Deployment services
            .AddSingleton<IDeploymentService, GitHubActionsService>()
            .AddSingleton<IDeploymentService, AzurePipelinesService>()
            // ViewModels
            .AddTransient<MainViewModel>()
            .AddTransient<DashboardViewModel>()
            .AddTransient<GitButlerViewModel>()
            .AddTransient<PullRequestsViewModel>()
            .AddTransient<WorkCenterViewModel>()
            .AddTransient<ConflictsViewModel>()
            .AddTransient<SulisViewModel>()
            .AddTransient<SettingsViewModel>()
            .AddTransient<DeploymentViewModel>()
            // Services
            .AddSingleton<INavigationService, NavigationService>()
            // Main window
            .AddSingleton<MainWindow>();

        _services = sc.BuildServiceProvider();

        // Init DB
        var db = _services.GetRequiredService<DatabaseConnection>();
        db.InitializeAsync().GetAwaiter().GetResult();

        // Start background services
        var polling = _services.GetRequiredService<IPrPollingService>();
        _ = polling.StartAsync();
        var digest = _services.GetRequiredService<DailyDigestService>();
        _ = digest.StartAsync();
        var sulis = _services.GetRequiredService<ISulisService>();
        _ = sulis.StartAsync();

        var nudge = _services.GetRequiredService<ReviewNudgeService>();
        _ = nudge.StartAsync();

        var watchdog = _services.GetRequiredService<WatchdogService>();
        _ = watchdog.StartAsync();

        var tray = _services.GetRequiredService<ITrayService>();
        tray.Initialize();

        var window = _services.GetRequiredService<MainWindow>();
        var vm = _services.GetRequiredService<MainViewModel>();
        window.DataContext = vm;
        vm.Initialize();
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Log.CloseAndFlush();
        base.OnExit(e);
    }
}

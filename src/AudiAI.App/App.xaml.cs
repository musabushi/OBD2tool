using System.IO;
using System.Windows;
using AudiAI.AI;
using AudiAI.App.Services;
using AudiAI.App.ViewModels;
using AudiAI.Communication.Bridge;
using AudiAI.Communication.Discovery;
using AudiAI.Communication.J2534;
using AudiAI.Communication.Sessions;
using AudiAI.Communication.Vas;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Reporting;
using AudiAI.Storage;
using AudiAI.Vehicle;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace AudiAI.App;

public partial class App : Application
{
    private ServiceProvider? _services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        AppPaths.EnsureCreated();

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                Path.Combine(AppPaths.LogDirectory, "audi-ai-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14)
            .CreateLogger();

        DispatcherUnhandledException += (_, args) =>
        {
            Log.Fatal(args.Exception, "Ohanterat undantag");
            MessageBox.Show(
                "Ett oväntat fel inträffade. Detaljer finns i loggen:\n" + AppPaths.LogDirectory,
                "AUDI AI DIAGNOSTIC",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            args.Handled = true;
        };

        try
        {
            var settings = new AppSettingsService();
            settings.Load();

            _services = ConfigureServices(settings);

            InitializeDatabase();

            var window = _services.GetRequiredService<MainWindow>();
            window.DataContext = _services.GetRequiredService<MainViewModel>();
            MainWindow = window;
            window.Show();
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Programmet kunde inte starta");
            MessageBox.Show(
                "Programmet kunde inte starta:\n" + ex.Message,
                "AUDI AI DIAGNOSTIC",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Log.CloseAndFlush();
        _services?.Dispose();
        base.OnExit(e);
    }

    private static ServiceProvider ConfigureServices(AppSettingsService settings)
    {
        var services = new ServiceCollection();

        services.AddSingleton(settings);
        services.AddSingleton(AudiA3_8P_Bgu.Create());

        services.AddSingleton<IJ2534Registry, WindowsJ2534Registry>();
        services.AddSingleton<IFileProbe, PhysicalFileProbe>();
        services.AddSingleton<IPeBitnessProbe, PeBitnessProbe>();
        services.AddSingleton<J2534RegistrationScanner>();

        services.AddSingleton<IPnpDeviceEnumerator, WindowsPnpDeviceEnumerator>();
        services.AddSingleton<Vas6154Detector>();

        services.AddSingleton<IInterfaceDiscoveryService, InterfaceDiscoveryService>();

        // Diagnostic sessions (Task 6). The manager is a singleton and owns one open session
        // per discovered interface. Each session type is transient so a fresh BridgeClient /
        // process is created per open; the manager caches open sessions by interface id.
        var j2534ExePath = Path.Combine(
            AppContext.BaseDirectory,
            "artifacts",
            "j2534host",
            "AudiAI.J2534Host.exe");
        services.AddSingleton<IDiagnosticSessionManager>(sp =>
        {
            var discovery = sp.GetRequiredService<IInterfaceDiscoveryService>();
            Func<string, BridgeClient> j2534Factory = _ =>
                BridgeClient.StartProcess(j2534ExePath, ["--j2534"]);
            return new DiagnosticSessionManager(
                discovery,
                j2534ExePath,
                j2534Factory,
                vasHost: "192.168.13.69",
                vasPort: 13400);
        });
        services.AddTransient<J2534DiagnosticSession>();
        services.AddTransient<Vas6154DiagnosticSession>();

        services.AddSingleton<IAiMechanicService, UnavailableAiMechanicService>();
        services.AddSingleton<IReportGenerator, UnavailableReportGenerator>();

        services.AddSingleton<DashboardViewModel>();
        services.AddSingleton<InterfacesViewModel>();
        services.AddSingleton<VehicleViewModel>();
        services.AddSingleton<DiagnosticsViewModel>();
        services.AddSingleton<AiMechanicViewModel>();
        services.AddSingleton<HistoryViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<MainViewModel>();

        services.AddSingleton<MainWindow>();

        return services.BuildServiceProvider();
    }

    private static void InitializeDatabase()
    {
        var options = new DbContextOptionsBuilder<AudiAiDbContext>()
            .UseSqlite($"Data Source={AppPaths.DatabasePath}")
            .Options;

        using var context = new AudiAiDbContext(options);
        context.Database.Migrate();
        Log.Information("Databas klar: {Path}", AppPaths.DatabasePath);
    }
}

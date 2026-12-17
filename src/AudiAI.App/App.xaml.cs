using System.IO;
using System.Net.Http;
using System.Windows;
using AudiAI.AI;
using AudiAI.App.Services;
using AudiAI.App.ViewModels;
using AudiAI.App.Views;
using AudiAI.Communication.Bridge;
using AudiAI.Communication.Discovery;
using AudiAI.Communication.Elm327;
using AudiAI.Communication.J2534;
using AudiAI.Communication.ObdII;
using AudiAI.Communication.Pdu;
using AudiAI.Communication.Sessions;
using AudiAI.Communication.Uds;
using AudiAI.Communication.Usb;
using AudiAI.Communication.Vas;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using AudiAI.Reporting;
using AudiAI.Storage;
using AudiAI.Vehicle;
using AudiAI.Vehicle.Vag;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace AudiAI.App;

public partial class App : Application
{
    private ServiceProvider? _services;
    private bool _showingError;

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
            args.Handled = true;
            ShowUnexpectedError();
        };

        try
        {
            var settings = new AppSettingsService();
            settings.Load();

            var qualifyTp20 = e.Args.Contains("--qualify-vw-tp20-ecu01", StringComparer.Ordinal);
            var qualifyTp20Sustained = e.Args.Contains("--qualify-vw-tp20-ecu01-sustained", StringComparer.Ordinal);
            var qualifyTp20Reconnect = e.Args.Contains("--qualify-vw-tp20-ecu01-reconnect", StringComparer.Ordinal);
            var obdQualification = ObdQualificationPolicy.FromArgs(e.Args);

            _services = ConfigureServices(settings,
                e.Args.Contains("--offline", StringComparer.Ordinal),
                qualifyTp20,
                qualifyTp20Sustained,
                qualifyTp20Reconnect,
                obdQualification.Mode,
                obdQualification.Scenario);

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
                "DiagCore AI",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private void ShowUnexpectedError()
    {
        if (_showingError)
        {
            return;
        }

        _showingError = true;
        try
        {
            if (MainWindow is { IsVisible: true } owner
                && owner.DataContext is MainViewModel viewModel)
            {
                try
                {
                    var dialog = new UiErrorDialog(viewModel.Text, AppPaths.LogDirectory) { Owner = owner };
                    dialog.ShowDialog();
                    return;
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Kunde inte visa appens felruta");
                }
            }

            MessageBox.Show("Ett oväntat fel inträffade. Logg finns i " + AppPaths.LogDirectory,
                "DiagCore AI", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _showingError = false;
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            if (_services is { } services)
            {
                services.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }
        finally
        {
            Log.CloseAndFlush();
        }
        base.OnExit(e);
    }

    internal static ServiceProvider ConfigureServices(AppSettingsService settings, bool offline = false,
        bool qualifyVwTp20 = false, bool qualifyVwTp20Sustained = false, bool qualifyVwTp20Reconnect = false,
        ObdQualificationMode obdQualification = ObdQualificationMode.None,
        ObdQualificationScenario obdScenario = ObdQualificationScenario.None)
    {
        var services = new ServiceCollection();
        var qualificationPolicy = new ObdQualificationPolicy(obdQualification, obdScenario);
        var qualificationMode = qualifyVwTp20 || qualifyVwTp20Sustained || qualifyVwTp20Reconnect ||
            qualificationPolicy.IsActive;

        services.AddLogging(builder =>
        {
            builder.AddSerilog(dispose: true);
        });

        services.AddSingleton(settings);
        services.AddSingleton(qualificationPolicy);
        services.AddSingleton(VehicleProfileRegistry.CreateDefault());

        services.AddSingleton<IJ2534Registry, WindowsJ2534Registry>();
        services.AddSingleton<IFileProbe, PhysicalFileProbe>();
        services.AddSingleton<IPeBitnessProbe, PeBitnessProbe>();
        services.AddSingleton<J2534RegistrationScanner>();

        services.AddSingleton<IPnpDeviceEnumerator, WindowsPnpDeviceEnumerator>();
        services.AddSingleton<IUsbDevicePathResolver, SetupApiUsbDevicePathResolver>();
        services.AddSingleton<Vas6154Detector>();
        services.AddSingleton<Elm327AdapterDetector>();

        if (offline)
        {
            services.AddSingleton<IInterfaceDiscoveryService>(new OfflineInterfaceDiscovery());
        }
        else
        {
            services.AddSingleton<IInterfaceDiscoveryService, InterfaceDiscoveryService>();
        }

        // Diagnostic sessions (Task 6). The manager is a singleton and owns one open session
        // per discovered interface. It constructs the concrete session with a fresh bridge
        // client on each open; the session types themselves are not DI-registered because
        // their constructors take transport arguments (BridgeClient / host+port).
        var j2534ExePath = J2534HostLocator.Resolve();
        Log.Information(
            "J2534 host resolved to {HostPath} (exists: {HostExists}, data directory: {DataDirectory})",
            j2534ExePath,
            File.Exists(j2534ExePath),
            AppPaths.RootDirectory);
        services.AddSingleton<IDiagnosticSessionManager>(sp =>
        {
            var discovery = sp.GetRequiredService<IInterfaceDiscoveryService>();
            // Each interface row names its own driver DLL, so the bridge loads exactly that
            // provider instead of always falling back to the default one.
            var qualificationArgs = qualificationPolicy.IsActive
                ? qualificationPolicy.ToBridgeArguments().ToArray()
                : Array.Empty<string>();

            Func<string, string?, BridgeClient> j2534Factory = (path, dllPath) =>
            {
                var args = new List<string> { "--j2534" };
                args.AddRange(qualificationArgs);
                if (!string.IsNullOrWhiteSpace(dllPath))
                {
                    args.Add("--dll");
                    args.Add(dllPath);
                }
                return BridgeClient.StartProcess(path, args.ToArray());
            };
            return new DiagnosticSessionManager(
                discovery,
                j2534ExePath,
                j2534Factory,
                vasHost: "192.168.13.69",
                vasPort: 13400,
                pduApiFactory: () => PduApiLoader.TryLoadDefault(out _),
                pduLog: message => Log.Information("PDU: {Step}", message),
                obdQualification: qualificationPolicy.Mode,
                obdScenario: qualificationPolicy.Scenario);
        });

        // OBD-II client bound to an already-open session. It never opens a new
        // connection to the car; the user opens sessions explicitly in InterfacesView.
        services.AddSingleton<DiagnosticWorkspace>();
        services.AddSingleton<IOBDIIClient>(sp => ObdRequestBoundary.Ensure(
            new WorkspaceObdClient(sp.GetRequiredService<DiagnosticWorkspace>())));

        // Read-only battery voltage monitoring (Mode 01 PID 0x42) over that same client.
        services.AddSingleton<BatteryVoltageService>();

        // Readiness/Emissions (Mode 01 PID 0x01) — readiness monitors, MIL, DTC count.
        services.AddSingleton<ReadinessService>();

        // Freeze Frame (Mode 02) — PID data captured when DTC was set.
        services.AddSingleton<FreezeFrameService>();

        // ECU Identification (UDS 0x22 F190-F199) — VIN, manufacturer, SW/HW versions, etc.
        services.AddSingleton<EcuIdentificationService>();

        // Serialized read-only OBD-II service (PIDs, bitmap, VIN, DTCs, freeze frame) over the
        // same client — one gate so live polling never runs parallel with other requests.
        services.AddSingleton<LiveDataService>();

        // Read-only UDS (0x22 / 0x19 0x02) over the already open session, with its own gate.
        services.AddSingleton<UdsService>();
        services.AddSingleton<IAutoScanUdsService>(sp => sp.GetRequiredService<UdsService>());
        services.AddSingleton<IAutoScanService, AutoScanService>();

        // Snapshot service for AI mechanic (read-only, uses LiveDataService gate).
        services.AddSingleton<IDiagnosticSnapshotService>(sp =>
            new DiagnosticSnapshotService(sp.GetRequiredService<LiveDataService>()));

        // Rule-based AI mechanic (offline, deterministic).
        services.AddSingleton<RuleBasedAiMechanic>();

        // AI provider settings from environment (never stores secrets).
        services.AddSingleton(sp => AiProviderSettings.FromEnvironment());

        // Optional LLM refiner (OpenAI-compatible endpoint - cloud or local).
        services.AddSingleton<IAiMechanicRefiner>(sp => new OpenAiCompatibleAiMechanic(
            new HttpClient { Timeout = TimeSpan.FromSeconds(20) },
            sp.GetRequiredService<AiProviderSettings>()));

        // Orchestrator: rules first, optional LLM rephrasing on top.
        services.AddSingleton<IAiMechanicService>(sp => new AiMechanicService(
            sp.GetRequiredService<RuleBasedAiMechanic>(),
            sp.GetRequiredService<IAiMechanicRefiner>()));

        services.AddSingleton<IReportGenerator, UnavailableReportGenerator>();

        // Localization service
        services.AddSingleton<LocalizationService>();

        // IDbContextFactory for Reports (database integration) - register explicitly BEFORE ReportsViewModel
        var dbOptions = new DbContextOptionsBuilder<AudiAiDbContext>()
            .UseSqlite($"Data Source={AppPaths.DatabasePath}")
            .Options;
        services.AddSingleton<IDbContextFactory<AudiAiDbContext>>(new SimpleDbContextFactory<AudiAiDbContext>(
            new DbContextOptionsBuilder<AudiAiDbContext>().UseSqlite($"Data Source={AppPaths.DatabasePath}").Options));

        services.AddSingleton<DashboardViewModel>(sp => new DashboardViewModel(
            sp.GetRequiredService<VehicleProfileRegistry>(),
            sp.GetRequiredService<BatteryVoltageService>(),
            sp.GetRequiredService<LocalizationService>(),
            allowBatteryPolling: !qualificationMode));
        services.AddSingleton(sp => new InterfacesViewModel(
            sp.GetRequiredService<IInterfaceDiscoveryService>(),
            sp.GetRequiredService<IDiagnosticSessionManager>(),
            sp.GetRequiredService<DiagnosticWorkspace>(),
            qualifyVwTp20,
            qualifyVwTp20Sustained,
            qualifyVwTp20Reconnect,
            obdQualification));
        services.AddSingleton<VehicleViewModel>(sp => new VehicleViewModel(
            sp.GetRequiredService<VehicleProfileRegistry>(),
            sp.GetRequiredService<LocalizationService>(),
            sp.GetRequiredService<DiagnosticWorkspace>()));
        services.AddSingleton<DiagnosticsViewModel>(sp =>
            new DiagnosticsViewModel(
                sp.GetRequiredService<UdsService>(),
                ecus: null,
                localization: sp.GetRequiredService<LocalizationService>()));
        services.AddSingleton<AiMechanicViewModel>(sp => new AiMechanicViewModel(
            sp.GetRequiredService<IDiagnosticSnapshotService>(),
            sp.GetRequiredService<IAiMechanicService>(),
            sp.GetRequiredService<VehicleProfileRegistry>(),
            sp.GetRequiredService<AiProviderSettings>()));
        services.AddSingleton<ReportsViewModel>(sp => new ReportsViewModel(
            sp.GetRequiredService<IDbContextFactory<AudiAiDbContext>>(),
            sp.GetRequiredService<LocalizationService>()));
        services.AddSingleton<ECUCodingViewModel>();
        services.AddSingleton<AdaptationsViewModel>();
        services.AddSingleton<HistoryViewModel>();
        services.AddSingleton<SettingsViewModel>(sp => new SettingsViewModel(
            sp.GetRequiredService<AppSettingsService>(),
            sp.GetRequiredService<AiProviderSettings>()));
        services.AddSingleton(sp =>
            new ObdIIViewModel(sp.GetRequiredService<LiveDataService>()));
        services.AddSingleton(sp =>
            new LiveDataViewModel(
                sp.GetRequiredService<LiveDataService>(),
                localization: sp.GetRequiredService<LocalizationService>(),
                allowPolling: !qualificationMode));
        services.AddSingleton(sp =>
            new ReadinessViewModel(sp.GetRequiredService<ReadinessService>(),
                sp.GetRequiredService<IOBDIIClient>()));
        services.AddSingleton(sp =>
            new FreezeFrameViewModel(sp.GetRequiredService<FreezeFrameService>(),
                sp.GetRequiredService<IOBDIIClient>()));
        services.AddSingleton(sp =>
            new EcuIdentificationViewModel(sp.GetRequiredService<EcuIdentificationService>(),
                sp.GetRequiredService<UdsService>()));
        services.AddSingleton(sp =>
            new AutoScanViewModel(sp.GetRequiredService<IAutoScanService>(),
                sp.GetRequiredService<IDiagnosticSessionManager>(),
                sp.GetRequiredService<LocalizationService>()));
        services.AddSingleton<VagCatalogExportService>();

        services.AddSingleton(sp => new VagLabelLibrary(
            AppPaths.ResolveVcdsLabelsDirectory(sp.GetRequiredService<AppSettingsService>().Current)));
        services.AddSingleton<VagCatalogViewModel>(sp => new VagCatalogViewModel(
            sp.GetRequiredService<VehicleProfileRegistry>(),
            sp.GetRequiredService<VagLabelLibrary>(),
            sp.GetRequiredService<AppSettingsService>(),
            sp.GetRequiredService<VagCatalogExportService>(),
            sp.GetRequiredService<LocalizationService>()));

        services.AddSingleton<VehicleSelectionViewModel>(sp => new VehicleSelectionViewModel(
            sp.GetRequiredService<VehicleProfileRegistry>(),
            sp.GetRequiredService<IDiagnosticSessionManager>(),
            sp.GetRequiredService<UdsService>(),
            localization: sp.GetRequiredService<LocalizationService>(),
            workspace: sp.GetRequiredService<DiagnosticWorkspace>()));
        services.AddSingleton<MainViewModel>(sp => new MainViewModel(
            sp.GetRequiredService<VehicleProfileRegistry>(),
            sp.GetRequiredService<DashboardViewModel>(),
            sp.GetRequiredService<InterfacesViewModel>(),
            sp.GetRequiredService<VehicleViewModel>(),
            sp.GetRequiredService<DiagnosticsViewModel>(),
            sp.GetRequiredService<AiMechanicViewModel>(),
            sp.GetRequiredService<HistoryViewModel>(),
            sp.GetRequiredService<SettingsViewModel>(),
            sp.GetRequiredService<ObdIIViewModel>(),
            sp.GetRequiredService<LiveDataViewModel>(),
            sp.GetRequiredService<VagCatalogViewModel>(),
            sp.GetRequiredService<ReportsViewModel>(),
            sp.GetRequiredService<ECUCodingViewModel>(),
            sp.GetRequiredService<AdaptationsViewModel>(),
            sp.GetRequiredService<AutoScanViewModel>(),
            sp.GetRequiredService<ReadinessViewModel>(),
            sp.GetRequiredService<FreezeFrameViewModel>(),
            sp.GetRequiredService<EcuIdentificationViewModel>(),
            sp.GetRequiredService<VehicleSelectionViewModel>(),
            sp.GetRequiredService<IDiagnosticSessionManager>(),
            sp.GetRequiredService<AppSettingsService>(),
            sp.GetRequiredService<LocalizationService>(),
            sp.GetRequiredService<DiagnosticWorkspace>()));

        services.AddSingleton<MainWindow>();
        services.AddSingleton<FreezeFrameView>();
        services.AddSingleton<EcuIdentificationView>();
        services.AddSingleton<ObdIIView>();

        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true
        });
    }

    private sealed class OfflineInterfaceDiscovery : IInterfaceDiscoveryService
    {
        public Task<IReadOnlyList<DiagnosticInterfaceDescriptor>> DiscoverAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DiagnosticInterfaceDescriptor>>([]);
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

using System.ComponentModel;
using System.Globalization;
using AudiAI.App.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AudiAI.App.ViewModels;

public sealed partial class MainViewModel
{
    private readonly AppSettingsService? _uiSettings;
    private readonly HashSet<InterfaceRowViewModel> _observedInterfaces = [];

    public LocalizationService Text { get; }
    public AiMechanicViewModel AiAssistant => _aiMechanic;
    public LiveDataViewModel LiveData => _liveData;
    public DashboardViewModel Dashboard => _dashboard;

    [ObservableProperty]
    private bool isLightTheme;

    [ObservableProperty]
    private bool isEnglish;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActiveAdapterLabel))]
    private string? activeAdapter;

    [ObservableProperty]
    private string? adapterTechnology;

    [ObservableProperty]
    private string sessionStatus = string.Empty;

    [ObservableProperty]
    private bool hasConnectionError;

    [ObservableProperty]
    private bool isDiscovering;

    [ObservableProperty]
    private bool hasOpenSession;

    /// <summary>True when the open session is the built-in simulator.</summary>
    public bool IsSimulatedSession => _workspace?.IsSimulated == true;

    public SessionConnectionState CurrentConnectionState => HasOpenSession
        ? SessionConnectionState.SessionOpen
        : ActiveAdapter is null ? SessionConnectionState.Disconnected : SessionConnectionState.AdapterConnected;

    public string BatterySourceText => BatteryState == BatteryGaugeState.NoSession
        ? Text["Shell_NotAvailable"] : Text["Shell_AdapterReading"];

    public string ActiveAdapterLabel => ActiveAdapter ?? Text["Shell_NoActiveAdapter"];

    public string ProtocolText => Text["Shell_Unverified"];

    public string ConnectionDetail => _interfaces.HasDiscoveryError ? _interfaces.LastScanText
        : HasConnectionError ? _interfaces.ConnectionStatusText : SessionStatus;

    public string LastSessionText => _interfaces.LastSessionOpenedAt is { } started
        ? started.ToLocalTime().ToString("g", Text.CurrentCulture)
        : Text["Shell_NotAvailable"];

    public string LanguageLabel => IsEnglish ? "EN" : "SV";

    [RelayCommand]
    private void NavigateTo(string key) => Navigate(Pages.FirstOrDefault(page => page.Key == key));

    [RelayCommand]
    private void OpenVehicleSelection(string? tab)
    {
        _vehicleSelection.IsIdentifyTabSelected = tab != "catalog";
        NavigateTo("vehicleselection");
    }

    [RelayCommand]
    private void ToggleTheme()
    {
        IsLightTheme = !IsLightTheme;
        if (_uiSettings is not null)
        {
            _uiSettings.Current.UseLightTheme = IsLightTheme;
            _uiSettings.Save();
        }
    }

    [RelayCommand]
    private void ToggleLanguage()
    {
        IsEnglish = !IsEnglish;
        Text.CurrentCulture = CultureInfo.GetCultureInfo(IsEnglish ? "en-US" : "sv-SE");
        foreach (var group in Pages.Select(page => page.Group).Distinct())
        {
            group.UpdateLanguage();
        }

        foreach (var page in Pages)
        {
            page.UpdateLanguage();
        }

        OnPropertyChanged(nameof(LanguageLabel));
        OnPropertyChanged(nameof(BatterySourceText));
        OnPropertyChanged(nameof(ActiveAdapterLabel));
        OnPropertyChanged(nameof(ProtocolText));
        UpdateConnectionStatus();
        if (_uiSettings is not null)
        {
            _uiSettings.Current.UiLanguage = Text.CurrentCulture.Name;
            _uiSettings.Save();
        }
    }

    private void UpdateProfile()
    {
        var profile = _vehicleProfileRegistry.SelectedProfile;
        VehicleSummary = profile is not null
            ? $"{profile.Manufacturer} {profile.Model} · {profile.ModelYear} · {profile.EngineCode}"
            : Text["Shell_NoVehicleSelected"];
    }

    private void ObserveInterfaces()
    {
        _observedInterfaces.RemoveWhere(row =>
        {
            if (_interfaces.Interfaces.Contains(row))
            {
                return false;
            }

            row.PropertyChanged -= OnInterfaceStateChanged;
            return true;
        });

        foreach (var row in _interfaces.Interfaces)
        {
            if (_observedInterfaces.Add(row))
            {
                row.PropertyChanged += OnInterfaceStateChanged;
            }
        }

        UpdateConnectionStatus();
    }

    private void OnInterfaceStateChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(InterfaceRowViewModel.IsConnected)
            or nameof(InterfaceRowViewModel.IsConnecting) or nameof(InterfaceRowViewModel.HasError))
        {
            UpdateConnectionStatus();
            if (args.PropertyName == nameof(InterfaceRowViewModel.IsConnected))
            {
                ApplyBattery(BatteryGauge.Compute(null));
            }
        }
    }

    private void UpdateConnectionStatus()
    {
        var open = _interfaces.Interfaces.Where(row => row.IsConnected && !row.IsConnecting).ToArray();
        var single = open.Length == 1 ? open[0] : null;
        _workspace?.UpdateSession(single?.Descriptor.Id);
        HasOpenSession = _workspace?.HasSession ?? open.Length > 0;
        _liveData.SetSessionState(HasOpenSession, _workspace?.IsSimulated == true);
        OnPropertyChanged(nameof(IsSimulatedSession));
        ActiveAdapter = single?.DisplayName;
        AdapterTechnology = single?.Technology;
        IsDiscovering = _interfaces.IsBusy;
        HasConnectionError = _interfaces.HasDiscoveryError || _interfaces.Interfaces.Any(row => row.HasError);

        SessionStatus = open.Length switch
        {
            > 1 => Text["Shell_MultipleSessions"],
            1 when _workspace?.IsSimulated == true => Text["VehicleSelection_SimulatorSession"],
            1 when HasOpenSession => Text["Shell_LinkOpen"],
            1 => Text["Shell_AdapterConnected"],
            _ when _interfaces.Interfaces.Any(row => row.IsConnecting) => Text["Status_Connecting"],
            _ => Text["Status_Disconnected"]
        };
        OnPropertyChanged(nameof(CurrentConnectionState));
        OnPropertyChanged(nameof(ConnectionDetail));
        OnPropertyChanged(nameof(LastSessionText));
    }
}

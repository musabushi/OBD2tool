using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using AudiAI.App.Services;
using AudiAI.App.ViewModels;
using Serilog;

namespace AudiAI.App;

public partial class MainWindow : Window
{
    private static readonly DependencyPropertyKey IsNarrowPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(IsNarrow), typeof(bool), typeof(MainWindow), new PropertyMetadata(false));

    public static readonly DependencyProperty IsNarrowProperty = IsNarrowPropertyKey.DependencyProperty;

    public bool IsNarrow => (bool)GetValue(IsNarrowProperty);

    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += OnViewModelChanged;

        Loaded += async (_, _) =>
        {
            if (DataContext is not MainViewModel viewModel)
            {
                return;
            }

            try
            {
                await viewModel.InitializeAsync();
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Initiering av gränssnittsdetektering misslyckades");
            }
        };
    }

    private void OnShellSizeChanged(object sender, SizeChangedEventArgs args) =>
        SetValue(IsNarrowPropertyKey, args.NewSize.Width < 980);

    private void OnViewModelChanged(object sender, DependencyPropertyChangedEventArgs args)
    {
        if (args.OldValue is MainViewModel previous)
        {
            previous.PropertyChanged -= OnPreferencesChanged;
        }

        if (args.NewValue is MainViewModel current)
        {
            var pages = CollectionViewSource.GetDefaultView(current.Pages);
            if (pages.GroupDescriptions.Count == 0)
            {
                pages.GroupDescriptions.Add(new PropertyGroupDescription(nameof(NavigationEntry.Group)));
            }

            current.PropertyChanged += OnPreferencesChanged;
            ApplyTheme(current);
        }
    }

    private void OnPreferencesChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(MainViewModel.IsLightTheme) && sender is MainViewModel current)
        {
            ApplyTheme(current);
        }
    }

    private static void ApplyTheme(MainViewModel current)
    {
        if (Application.Current is { } app)
        {
            UiTheme.Apply(app.Resources, current.IsLightTheme);
            SkiaSharp.SKColor ChartColor(string key)
            {
                var color = ((System.Windows.Media.SolidColorBrush)app.FindResource(key)).Color;
                return new(color.R, color.G, color.B, color.A);
            }
            current.LiveData.ApplyChartTheme(ChartColor("TextSecondaryBrush"), ChartColor("BorderBrush"),
                ChartColor("PrimaryBrush"), ChartColor("SecondaryBrush"));
        }
    }

    private void OnMinimizeClick(object sender, RoutedEventArgs e) =>
        WindowState = WindowState.Minimized;

    private void OnMaximizeRestoreClick(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnCloseClick(object sender, RoutedEventArgs e) =>
        Close();
}

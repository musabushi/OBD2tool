using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AudiAI.App.Controls;

/// <summary>
/// Analog instrument dial. Pure presentation: it never computes a measurement, it only
/// displays a value and a needle angle that the view model has already derived from an
/// observed reading. Unavailable dials dim to a clearly readable placeholder.
/// </summary>
public partial class GaugeDial : UserControl
{
    public static readonly DependencyProperty ChartTitleProperty = DependencyProperty.Register(
        nameof(ChartTitle), typeof(string), typeof(GaugeDial), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ValueTextProperty = DependencyProperty.Register(
        nameof(ValueText), typeof(string), typeof(GaugeDial), new PropertyMetadata("—"));

    public static readonly DependencyProperty CaptionProperty = DependencyProperty.Register(
        nameof(Caption), typeof(string), typeof(GaugeDial), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty NeedleAngleProperty = DependencyProperty.Register(
        nameof(NeedleAngle), typeof(double), typeof(GaugeDial), new PropertyMetadata(-135.0));

    public static readonly DependencyProperty AccentProperty = DependencyProperty.Register(
        nameof(Accent), typeof(Brush), typeof(GaugeDial),
        new PropertyMetadata(new SolidColorBrush(Color.FromRgb(0xFF, 0x79, 0x00))));

    public static readonly DependencyProperty IsAvailableProperty = DependencyProperty.Register(
        nameof(IsAvailable), typeof(bool), typeof(GaugeDial), new PropertyMetadata(true));

    public GaugeDial()
    {
        InitializeComponent();
    }

    public string ChartTitle
    {
        get => (string)GetValue(ChartTitleProperty);
        set => SetValue(ChartTitleProperty, value);
    }

    public string ValueText
    {
        get => (string)GetValue(ValueTextProperty);
        set => SetValue(ValueTextProperty, value);
    }

    public string Caption
    {
        get => (string)GetValue(CaptionProperty);
        set => SetValue(CaptionProperty, value);
    }

    public double NeedleAngle
    {
        get => (double)GetValue(NeedleAngleProperty);
        set => SetValue(NeedleAngleProperty, value);
    }

    public Brush Accent
    {
        get => (Brush)GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    public bool IsAvailable
    {
        get => (bool)GetValue(IsAvailableProperty);
        set => SetValue(IsAvailableProperty, value);
    }
}

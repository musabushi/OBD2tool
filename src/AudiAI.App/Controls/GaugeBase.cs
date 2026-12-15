using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using AudiAI.App.ViewModels;
using AudiAI.Core.Models;

namespace AudiAI.App.Controls;

/// <summary>
/// Base class for automotive gauges with fully configurable ranges, ticks, warning/critical zones.
/// Derives from Control and builds its visual tree in code to avoid XAML inheritance limitations.
/// </summary>
public class GaugeBase : Control
{
    #region Dependency Properties

    public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(
        nameof(Minimum), typeof(double), typeof(GaugeBase),
        new PropertyMetadata(0.0, OnGaugePropertyChanged));

    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
        nameof(Maximum), typeof(double), typeof(GaugeBase),
        new PropertyMetadata(100.0, OnGaugePropertyChanged));

    public static readonly DependencyProperty MajorTickIntervalProperty = DependencyProperty.Register(
        nameof(MajorTickInterval), typeof(double), typeof(GaugeBase),
        new PropertyMetadata(10.0, OnGaugePropertyChanged));

    public static readonly DependencyProperty MinorTickIntervalProperty = DependencyProperty.Register(
        nameof(MinorTickInterval), typeof(double), typeof(GaugeBase),
        new PropertyMetadata(2.0, OnGaugePropertyChanged));

    public static readonly DependencyProperty WarningRangeStartProperty = DependencyProperty.Register(
        nameof(WarningRangeStart), typeof(double?), typeof(GaugeBase),
        new PropertyMetadata(null, OnGaugePropertyChanged));

    public static readonly DependencyProperty WarningRangeEndProperty = DependencyProperty.Register(
        nameof(WarningRangeEnd), typeof(double?), typeof(GaugeBase),
        new PropertyMetadata(null, OnGaugePropertyChanged));

    public static readonly DependencyProperty CriticalRangeStartProperty = DependencyProperty.Register(
        nameof(CriticalRangeStart), typeof(double?), typeof(GaugeBase),
        new PropertyMetadata(null, OnGaugePropertyChanged));

    public static readonly DependencyProperty CriticalRangeEndProperty = DependencyProperty.Register(
        nameof(CriticalRangeEnd), typeof(double?), typeof(GaugeBase),
        new PropertyMetadata(null, OnGaugePropertyChanged));

    public static readonly DependencyProperty UnitProperty = DependencyProperty.Register(
        nameof(Unit), typeof(string), typeof(GaugeBase),
        new PropertyMetadata(string.Empty, OnGaugePropertyChanged));

    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(GaugeBase),
        new PropertyMetadata(string.Empty, OnGaugePropertyChanged));

    public static readonly DependencyProperty UnavailableTextProperty = DependencyProperty.Register(
        nameof(UnavailableText), typeof(string), typeof(GaugeBase),
        new PropertyMetadata("Ej tillgänglig", OnAvailabilityChanged));

    public string UnavailableText
    {
        get => (string)GetValue(UnavailableTextProperty);
        set => SetValue(UnavailableTextProperty, value);
    }

    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double?), typeof(GaugeBase),
        new PropertyMetadata(null, OnValueChanged));

    public static readonly DependencyProperty IsAvailableProperty = DependencyProperty.Register(
        nameof(IsAvailable), typeof(bool), typeof(GaugeBase),
        new PropertyMetadata(true, OnAvailabilityChanged));

    public static readonly DependencyProperty ProvenanceProperty = DependencyProperty.Register(
        nameof(Provenance), typeof(MeasurementProvenance), typeof(GaugeBase),
        new PropertyMetadata(MeasurementProvenance.UnknownProvenance, OnProvenanceChanged));

    #endregion

    #region Properties

    public double Minimum
    {
        get => (double)GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public double MajorTickInterval
    {
        get => (double)GetValue(MajorTickIntervalProperty);
        set => SetValue(MajorTickIntervalProperty, value);
    }

    public double MinorTickInterval
    {
        get => (double)GetValue(MinorTickIntervalProperty);
        set => SetValue(MinorTickIntervalProperty, value);
    }

    public double? WarningRangeStart
    {
        get => (double?)GetValue(WarningRangeStartProperty);
        set => SetValue(WarningRangeStartProperty, value);
    }

    public double? WarningRangeEnd
    {
        get => (double?)GetValue(WarningRangeEndProperty);
        set => SetValue(WarningRangeEndProperty, value);
    }

    public double? CriticalRangeStart
    {
        get => (double?)GetValue(CriticalRangeStartProperty);
        set => SetValue(CriticalRangeStartProperty, value);
    }

    public double? CriticalRangeEnd
    {
        get => (double?)GetValue(CriticalRangeEndProperty);
        set => SetValue(CriticalRangeEndProperty, value);
    }

    public string Unit
    {
        get => (string)GetValue(UnitProperty);
        set => SetValue(UnitProperty, value);
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public double? Value
    {
        get => (double?)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public bool IsAvailable
    {
        get => (bool)GetValue(IsAvailableProperty);
        set => SetValue(IsAvailableProperty, value);
    }

    public MeasurementProvenance Provenance
    {
        get => (MeasurementProvenance)GetValue(ProvenanceProperty);
        set => SetValue(ProvenanceProperty, value);
    }

    #endregion

    #region Visual Elements (named parts)

    private Canvas? _gaugeCanvas;
    private Path? _trackPath;
    private Path? _warningArcPath;
    private Path? _criticalArcPath;
    private Path? _valueArcPath;
    private Canvas? _majorTicksCanvas;
    private Canvas? _minorTicksCanvas;
    private Path? _needlePath;
    private RotateTransform? _needleTransform;
    private TextBlock? _titleText;
    private TextBlock? _valueText;
    private TextBlock? _unitText;
    private TextBlock? _captionText;

    private bool _templateApplied;

    #endregion

    static GaugeBase()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(GaugeBase), new FrameworkPropertyMetadata(typeof(GaugeBase)));
    }

    public GaugeBase()
    {
        // Ensure the control can focus and receive keyboard input if needed
        Focusable = false;
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();

        // Get template parts
        _gaugeCanvas = GetTemplateChild("PART_GaugeCanvas") as Canvas;
        _trackPath = GetTemplateChild("PART_TrackPath") as Path;
        _warningArcPath = GetTemplateChild("PART_WarningArcPath") as Path;
        _criticalArcPath = GetTemplateChild("PART_CriticalArcPath") as Path;
        _valueArcPath = GetTemplateChild("PART_ValueArcPath") as Path;
        _majorTicksCanvas = GetTemplateChild("PART_MajorTicksCanvas") as Canvas;
        _minorTicksCanvas = GetTemplateChild("PART_MinorTicksCanvas") as Canvas;
        _needlePath = GetTemplateChild("PART_NeedlePath") as Path;
        _needleTransform = _needlePath?.RenderTransform as RotateTransform;
        _titleText = GetTemplateChild("PART_TitleText") as TextBlock;
        _valueText = GetTemplateChild("PART_ValueText") as TextBlock;
        _unitText = GetTemplateChild("PART_UnitText") as TextBlock;
        _captionText = GetTemplateChild("PART_CaptionText") as TextBlock;

        _templateApplied = true;
        RenderGauge();
        UpdateAvailabilityVisual();
    }

    private static void OnGaugePropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is GaugeBase gauge && gauge._templateApplied)
        {
            gauge.RenderGauge();
            gauge.UpdateAvailabilityVisual();
        }
    }

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is GaugeBase gauge && gauge._templateApplied)
        {
            gauge.UpdateAvailabilityVisual();
        }
    }

    private static void OnAvailabilityChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is GaugeBase gauge && gauge._templateApplied)
        {
            gauge.UpdateAvailabilityVisual();
        }
    }

    private static void OnProvenanceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is GaugeBase gauge && gauge._templateApplied)
        {
            gauge.UpdateProvenanceVisual();
        }
    }

    private void RenderGauge()
    {
        if (_gaugeCanvas == null) return;

        const double startAngle = -135;
        const double sweepAngle = 270;
        const double centerX = 120;
        const double centerY = 120;
        const double radius = 104;

        var range = Maximum - Minimum;
        if (range <= 0) return;

        // Background track (full sweep)
        if (_trackPath != null)
            _trackPath.Data = CreateArcGeometry(centerX, centerY, radius, startAngle, sweepAngle);

        // Warning range arc
        if (_warningArcPath != null)
        {
            if (WarningRangeStart.HasValue && WarningRangeEnd.HasValue && WarningRangeStart < WarningRangeEnd)
            {
                var ws = Math.Max(Minimum, WarningRangeStart.Value);
                var we = Math.Min(Maximum, WarningRangeEnd.Value);
                if (ws < we)
                {
                    var start = startAngle + (ws - Minimum) / range * sweepAngle;
                    var sweep = (we - ws) / range * sweepAngle;
                    _warningArcPath.Data = CreateArcGeometry(centerX, centerY, radius, start, sweep);
                    _warningArcPath.Visibility = Visibility.Visible;
                }
                else
                {
                    _warningArcPath.Visibility = Visibility.Collapsed;
                }
            }
            else
            {
                _warningArcPath.Visibility = Visibility.Collapsed;
            }
        }

        // Critical range arc
        if (_criticalArcPath != null)
        {
            if (CriticalRangeStart.HasValue && CriticalRangeEnd.HasValue && CriticalRangeStart < CriticalRangeEnd)
            {
                var cs = Math.Max(Minimum, CriticalRangeStart.Value);
                var ce = Math.Min(Maximum, CriticalRangeEnd.Value);
                if (cs < ce)
                {
                    var start = startAngle + (cs - Minimum) / range * sweepAngle;
                    var sweep = (ce - cs) / range * sweepAngle;
                    _criticalArcPath.Data = CreateArcGeometry(centerX, centerY, radius, start, sweep);
                    _criticalArcPath.Visibility = Visibility.Visible;
                }
                else
                {
                    _criticalArcPath.Visibility = Visibility.Collapsed;
                }
            }
            else
            {
                _criticalArcPath.Visibility = Visibility.Collapsed;
            }
        }

        // Value arc (initially hidden, shown when value available)
        if (_valueArcPath != null)
            _valueArcPath.Visibility = Visibility.Collapsed;

        // Major ticks
        if (_majorTicksCanvas != null)
            RenderTicks(_majorTicksCanvas, MajorTickInterval, 14, 1.0);

        // Minor ticks
        if (_minorTicksCanvas != null)
            RenderTicks(_minorTicksCanvas, MinorTickInterval, 7, 0.6);

        // Title
        if (_titleText != null)
            _titleText.Text = Title;

        // Unit
        if (_unitText != null)
            _unitText.Text = Unit;
    }

    private void UpdateValueVisual()
    {
        if (_valueArcPath == null || _needleTransform == null) return;

        const double startAngle = -135;
        const double sweepAngle = 270;
        const double centerX = 120;
        const double centerY = 120;
        const double radius = 104;

        var range = Maximum - Minimum;
        if (range <= 0 || !Value.HasValue) return;

        var clampedValue = Math.Clamp(Value.Value, Minimum, Maximum);
        var sweep = (clampedValue - Minimum) / range * sweepAngle;

        // Value arc
        _valueArcPath.Data = CreateArcGeometry(centerX, centerY, radius, startAngle, sweep);
        _valueArcPath.Visibility = IsAvailable ? Visibility.Visible : Visibility.Collapsed;

        // Needle
        var needleAngle = startAngle + sweep;
        _needleTransform.Angle = needleAngle;
        var needleVisible = IsAvailable && Value.HasValue;
        if (_needlePath != null)
            _needlePath.Visibility = needleVisible ? Visibility.Visible : Visibility.Collapsed;
        // Only the arc and pointer are limited to the scale.
        if (_valueText != null)
            _valueText.Text = Value.Value.ToString("0.##", System.Globalization.CultureInfo.CurrentCulture);
    }

    private void UpdateAvailabilityVisual()
    {
        if (_gaugeCanvas == null) return;

        var available = IsAvailable && Value.HasValue;
        var opacity = available ? 1.0 : 0.42;
        _gaugeCanvas.Opacity = opacity;

        if (!available)
        {
            if (_valueText != null) _valueText.Text = "—";
            if (_captionText != null) _captionText.Text = UnavailableText;
            if (_needlePath != null) _needlePath.Visibility = Visibility.Collapsed;
            if (_valueArcPath != null) _valueArcPath.Visibility = Visibility.Collapsed;
        }
        else
        {
            if (_captionText != null) _captionText.Text = string.Empty;
            UpdateValueVisual();
        }
    }

    private void UpdateProvenanceVisual()
    {
        // Provenance could affect needle/value arc color in the future
        // For now, the value arc is always cyan (#00D9F5)
    }

    private static PathGeometry CreateArcGeometry(double centerX, double centerY, double radius, double startAngle, double sweepAngle)
    {
        var startRad = startAngle * Math.PI / 180.0;
        var endRad = (startAngle + sweepAngle) * Math.PI / 180.0;

        var startPoint = new Point(
            centerX + radius * Math.Cos(startRad),
            centerY + radius * Math.Sin(startRad));

        var endPoint = new Point(
            centerX + radius * Math.Cos(endRad),
            centerY + radius * Math.Sin(endRad));

        var isLargeArc = sweepAngle > 180;

        var figure = new PathFigure { StartPoint = startPoint };
        figure.Segments.Add(new ArcSegment
        {
            Point = endPoint,
            Size = new Size(radius, radius),
            IsLargeArc = isLargeArc,
            SweepDirection = SweepDirection.Clockwise
        });

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        return geometry;
    }

    private void RenderTicks(Canvas canvas, double interval, double length, double opacity)
    {
        canvas.Children.Clear();

        if (interval <= 0) return;

        const double centerX = 120;
        const double centerY = 120;
        const double radius = 104;
        const double startAngle = -135;
        const double sweepAngle = 270;

        var range = Maximum - Minimum;
        if (range <= 0) return;

        var tickCount = (int)Math.Floor(range / interval) + 1;

        for (int i = 0; i <= tickCount; i++)
        {
            var value = Minimum + i * interval;
            if (value > Maximum + 0.001) break;

            var angle = startAngle + (value - Minimum) / range * sweepAngle;
            var rad = angle * Math.PI / 180.0;

            var innerX = centerX + (radius - length) * Math.Cos(rad);
            var innerY = centerY + (radius - length) * Math.Sin(rad);
            var outerX = centerX + radius * Math.Cos(rad);
            var outerY = centerY + radius * Math.Sin(rad);

            var line = new Line
            {
                X1 = innerX,
                Y1 = innerY,
                X2 = outerX,
                Y2 = outerY,
                StrokeThickness = 1.5,
                Opacity = opacity
            };

            line.SetResourceReference(Shape.StrokeProperty, "TextMutedBrush");
            canvas.Children.Add(line);
        }
    }
}

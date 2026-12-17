using System.Windows;

namespace AudiAI.App.Converters;

/// <summary>
/// Freezable data proxy for bindings that sit outside the visual tree (for example
/// <see cref="System.Windows.Controls.DataGridColumn"/> headers). Put one in a view's
/// resources and bind through it to reach the view model.
/// </summary>
public sealed class BindingProxy : Freezable
{
    public static readonly DependencyProperty DataProperty = DependencyProperty.Register(
        nameof(Data), typeof(object), typeof(BindingProxy), new UIPropertyMetadata(null));

    public object? Data
    {
        get => GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    protected override Freezable CreateInstanceCore() => new BindingProxy();
}

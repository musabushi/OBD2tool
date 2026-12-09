using System.Windows.Controls;

namespace AudiAI.App.Views;

/// <summary>
/// VAG-katalog: mätblock från den lokala VCDS-installationen, per artikelnummer
/// eller per chassi. Ingen hårdvarukontakt.
/// </summary>
public partial class VagCatalogView : UserControl
{
    public VagCatalogView() => InitializeComponent();
}

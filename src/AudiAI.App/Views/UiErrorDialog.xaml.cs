using System.Windows;
using AudiAI.App.Services;

namespace AudiAI.App.Views;

internal partial class UiErrorDialog : Window
{
    public UiErrorDialog(LocalizationService text, string logPath)
    {
        InitializeComponent();
        Heading.Text = text["Shell_UnexpectedError"];
        Details.Text = text["Shell_LogDetails"];
        LogPath.Text = logPath;
    }
}

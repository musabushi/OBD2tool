using System.Windows;
using AudiAI.App.ViewModels;
using Serilog;

namespace AudiAI.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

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
}

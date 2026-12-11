using System.Diagnostics;
using System.Windows;
using WinPilot.Core.Services;

namespace WinPilot.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private void RunAction_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string actionId })
            return;

        var action = ActionCatalog.GetStarterActions()
            .FirstOrDefault(item => item.Id == actionId);

        if (action?.SettingsUri is null)
            return;

        try
        {
            Process.Start(new ProcessStartInfo(action.SettingsUri)
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"לא ניתן לפתוח את ההגדרה המבוקשת.\n{ex.Message}",
                "WinPilot",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void ShowCatalog_Click(object sender, RoutedEventArgs e)
    {
        var names = string.Join(Environment.NewLine,
            ActionCatalog.GetStarterActions().Select(action => $"• {action.Name} — {action.Description}"));

        MessageBox.Show(names, "ספריית הפעולות הראשונית",
            MessageBoxButton.OK, MessageBoxImage.Information);
    }
}

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WinPilot.Core.Models;
using WinPilot.Core.Services;

namespace WinPilot.App;

public partial class MainWindow : Window
{
    private readonly DiscoveryService _discoveryService = new();
    private readonly ObservableCollection<DiscoveryFinding> _findings = [];
    private IReadOnlyList<HiddenCapability> _allCapabilities = HiddenCapabilityCatalog.All;

    public MainWindow()
    {
        InitializeComponent();
        FindingsGrid.ItemsSource = _findings;
        HiddenCapabilitiesItems.ItemsSource = _allCapabilities;
    }

    private void DashboardNav_Click(object sender, RoutedEventArgs e) => ShowPage(DashboardPage, "לוח הבקרה");

    private void DiscoveryNav_Click(object sender, RoutedEventArgs e) => ShowPage(DiscoveryPage, "סריקת המחשב");

    private void HiddenNav_Click(object sender, RoutedEventArgs e) => ShowPage(HiddenPage, "הגדרות ויכולות נסתרות");

    private void ShowPage(UIElement page, string title)
    {
        DashboardPage.Visibility = Visibility.Collapsed;
        DiscoveryPage.Visibility = Visibility.Collapsed;
        HiddenPage.Visibility = Visibility.Collapsed;
        page.Visibility = Visibility.Visible;
        BreadcrumbText.Text = $"WinPilot  ›  {title}";
    }

    private async void ScanButton_Click(object sender, RoutedEventArgs e)
    {
        ScanButton.IsEnabled = false;
        ScanButton.Content = "סורק...";
        ScanStatusText.Text = "אוסף מידע ממקורות Windows. הסריקה עשויה להימשך מעט זמן...";
        _findings.Clear();

        try
        {
            var results = await _discoveryService.ScanAsync();
            foreach (var finding in results)
                _findings.Add(finding);

            ScanStatusText.Text = $"הסריקה הסתיימה. התגלו {_findings.Count} ממצאים. הסריקה לקריאה בלבד ולא שינתה דבר במערכת.";
        }
        catch (Exception ex)
        {
            ScanStatusText.Text = $"הסריקה לא הושלמה: {ex.Message}";
            ShowThemedDialog("שגיאה בסריקה", ex.Message);
        }
        finally
        {
            ScanButton.IsEnabled = true;
            ScanButton.Content = "התחל סריקה";
        }
    }

    private void HiddenSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (HiddenCapabilitiesItems is null)
            return;

        var query = HiddenSearchBox.Text.Trim();
        HiddenCapabilitiesItems.ItemsSource = string.IsNullOrWhiteSpace(query)
            ? _allCapabilities
            : _allCapabilities.Where(item =>
                item.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                item.Description.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                item.Category.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                item.Mechanism.Contains(query, StringComparison.CurrentCultureIgnoreCase)).ToList();
    }

    private void CopyCapability_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string value } && !string.IsNullOrWhiteSpace(value))
        {
            try
            {
                Clipboard.SetText(value);
                ScanStatusText.Text = "הפקודה או הקישור הועתקו ללוח.";
            }
            catch (Exception ex)
            {
                ShowThemedDialog("לא ניתן להעתיק", ex.Message);
            }
        }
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
            Process.Start(new ProcessStartInfo(action.SettingsUri) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ShowThemedDialog("לא ניתן לפתוח את ההגדרה", ex.Message);
        }
    }

    private void ShowCatalog_Click(object sender, RoutedEventArgs e)
    {
        var names = string.Join(Environment.NewLine,
            ActionCatalog.GetStarterActions().Select(action => $"• {action.Name} — {action.Description}"));
        ShowThemedDialog("ספריית הפעולות הראשונית", names);
    }

    private void ShowThemedDialog(string title, string message)
    {
        var dialog = new Window
        {
            Title = title,
            Owner = this,
            Width = 520,
            SizeToContent = SizeToContent.Height,
            MinHeight = 180,
            MaxHeight = 620,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            Background = new SolidColorBrush(Color.FromRgb(243, 243, 243)),
            FlowDirection = FlowDirection.RightToLeft,
            FontFamily = new FontFamily("Segoe UI")
        };

        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 20,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(26, 26, 26)),
            Margin = new Thickness(0, 0, 0, 14)
        });
        root.Children.Add(new TextBlock
        {
            Text = message,
            FontSize = 13,
            TextWrapping = TextWrapping.Wrap,
            Foreground = new SolidColorBrush(Color.FromRgb(65, 65, 65)),
            Margin = new Thickness(0, 0, 0, 22)
        });

        var close = new Button
        {
            Content = "סגור",
            Width = 92,
            HorizontalAlignment = HorizontalAlignment.Left,
            IsDefault = true,
            Padding = new Thickness(14, 8, 14, 8)
        };
        close.Click += (_, _) => dialog.Close();
        root.Children.Add(close);

        dialog.Content = new Border
        {
            Background = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(225, 225, 225)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Child = root
        };
        dialog.ShowDialog();
    }
}

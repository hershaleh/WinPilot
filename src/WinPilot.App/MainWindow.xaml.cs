using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Security.Principal;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using WinPilot.Core.Models;
using WinPilot.Core.Services;

namespace WinPilot.App;

public partial class MainWindow : Window
{
    private readonly DiscoveryService _discoveryService = new();
    private readonly FindingActionAdvisor _actionAdvisor = new();
    private readonly ActionPreflightService _preflightService = new();
    private readonly DiagnosticService _diagnosticService = new();
    private readonly DiagnosticKnowledgeRepository _diagnosticRepository = new();
    private readonly DiagnosticProbeService _diagnosticProbeService = new();
    private IReadOnlyList<DiagnosticToolDefinition> _diagnosticTools = [];
    private IReadOnlyList<DiagnosticToolDefinition> _currentDiagnosticToolSet = [];
    private readonly ObservableCollection<DiscoveryFinding> _findings = [];
    private readonly ICollectionView _findingsView;
    private readonly IReadOnlyList<HiddenCapability> _allCapabilities = HiddenCapabilityCatalog.All;

    public MainWindow()
    {
        InitializeComponent();
        try
        {
            var toolCatalog = DiagnosticToolCatalog.Load();
            _diagnosticTools = toolCatalog.Tools;
            _currentDiagnosticToolSet = _diagnosticTools;
            DiagnosticToolsItems.ItemsSource = _diagnosticTools;
            DiagnosticToolsStatusText.Text = $"מאגר כלי אבחון {toolCatalog.CatalogVersion} · {_diagnosticTools.Count} כלים · {toolCatalog.Sources.Count} מקורות רשמיים";
        }
        catch (Exception ex)
        {
            DiagnosticToolsStatusText.Text = $"לא ניתן לטעון את קטלוג הכלים: {ex.Message}";
        }

        _findingsView = CollectionViewSource.GetDefaultView(_findings);
        _findingsView.Filter = FilterFinding;
        FindingsGrid.ItemsSource = _findingsView;

        HiddenCapabilitiesItems.ItemsSource = _allCapabilities;
        HiddenCategoryFilter.ItemsSource = new[] { "כל הקטגוריות" }
            .Concat(_allCapabilities.Select(item => item.Category).Distinct().OrderBy(value => value))
            .ToList();
        HiddenCategoryFilter.SelectedIndex = 0;
    }

    private void DashboardNav_Click(object sender, RoutedEventArgs e) => ShowPage(DashboardPage, "לוח הבקרה");

    private void DiscoveryNav_Click(object sender, RoutedEventArgs e) => ShowPage(DiscoveryPage, "סריקת המחשב");

    private void DiagnosticsNav_Click(object sender, RoutedEventArgs e) => ShowPage(DiagnosticPage, "אבחון תקלות");

    private async void AnalyzeDiagnostic_Click(object sender, RoutedEventArgs e)
    {
        var description = DiagnosticDescriptionBox.Text;
        if (string.IsNullOrWhiteSpace(description))
        {
            DiagnosticStatusText.Text = "יש לתאר את התקלה לפני האבחון.";
            DiagnosticResultsItems.ItemsSource = null;
            return;
        }

        try
        {
            DiagnosticStatusText.Text = OfflineDiagnosticsCheck.IsChecked == true
                ? "טוען את מאגר האבחון המקומי..."
                : "מתחבר ל-GitHub ומוריד את מאגר האבחון העדכני...";

            var snapshot = OfflineDiagnosticsCheck.IsChecked == true
                ? await _diagnosticRepository.LoadOfflineAsync()
                : await _diagnosticRepository.DownloadLatestAsync();

            var matches = _diagnosticService.AnalyzeDescription(description, snapshot.Entries);
            DiagnosticResultsItems.ItemsSource = matches;
            var recommendedTools = DiagnosticToolCatalog.GetRecommendedTools(_diagnosticTools, matches.Select(match => match.Entry.Id));
            _currentDiagnosticToolSet = recommendedTools.Count > 0 ? recommendedTools : _diagnosticTools;
            DiagnosticToolsItems.ItemsSource = _currentDiagnosticToolSet;
            DiagnosticToolsSearchBox.Text = string.Empty;
            DiagnosticToolsStatusText.Text = recommendedTools.Count > 0
                ? $"כלים רלוונטיים להתאמות שנמצאו: {recommendedTools.Count} מתוך {_diagnosticTools.Count}. אפשר לחפש בכל המאגר."
                : $"לא נמצאה התאמת כלי ישירה; מוצגים כל {_diagnosticTools.Count} הכלים.";
            DiagnosticCatalogVersionText.Text = $"מאגר {snapshot.CatalogVersion} · {snapshot.Entries.Count} תקלות";
            DiagnosticStatusText.Text = matches.Count == 0
                ? "לא נמצאה התאמה מספקת במאגר. אפשר לנסח מחדש או להרחיב פרטים."
                : $"נמצאו {matches.Count} כיווני חקירה במאגר {snapshot.CatalogVersion}. התאמה אינה הוכחה לתקלה.";
        }
        catch (Exception ex)
        {
            DiagnosticResultsItems.ItemsSource = null;
            DiagnosticStatusText.Text = OfflineDiagnosticsCheck.IsChecked == true
                ? $"לא ניתן לטעון מאגר מקומי: {ex.Message}"
                : $"לא ניתן לטעון את המאגר מ-GitHub. בדוק חיבור לרשת או הורד מראש עותק אופליין. {ex.Message}";
        }
    }

    private async void RunDiagnosticProbe_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string diagnosticId } ||
            string.IsNullOrWhiteSpace(diagnosticId))
            return;

        if (MessageBox.Show(this,
            "WinPilot יאסוף מידע אבחוני לקריאה בלבד, כגון אירועי Windows, רכיבי Shell ונתוני מערכת. לא יבוצעו שינויים במחשב. להמשיך?",
            "אישור איסוף ראיות", MessageBoxButton.YesNo, MessageBoxImage.Information) != MessageBoxResult.Yes)
            return;

        DiagnosticEvidenceStatusText.Text = "מריץ בדיקות ממוקדות... ייתכן שיידרשו מספר שניות.";
        DiagnosticEvidenceItems.ItemsSource = null;
        try
        {
            var report = await _diagnosticProbeService.RunAsync(diagnosticId);
            DiagnosticEvidenceItems.ItemsSource = report.Evidence;
            DiagnosticEvidenceStatusText.Text =
                $"נאספו {report.Evidence.Count} פריטי מידע · {report.CollectedAt.ToLocalTime():g}. הממצאים הם ראיות לבדיקה, לא הוכחה אוטומטית לגורם התקלה.";
        }
        catch (Exception ex)
        {
            DiagnosticEvidenceStatusText.Text = $"הבדיקה לא הושלמה: {ex.Message}";
        }
    }

    private async void DownloadDiagnosticCatalog_Click(object sender, RoutedEventArgs e)
    {
        DiagnosticStatusText.Text = "מוריד את מאגר האבחון מ-GitHub...";
        try
        {
            var snapshot = await _diagnosticRepository.DownloadOfflineCopyAsync();
            DiagnosticCatalogVersionText.Text = $"נשמר מקומית: {snapshot.CatalogVersion} · {snapshot.Entries.Count} תקלות";
            DiagnosticStatusText.Text = "המאגר נשמר במחשב. אפשר כעת לאבחן גם ללא חיבור לאינטרנט.";
        }
        catch (Exception ex)
        {
            DiagnosticStatusText.Text = $"הורדת המאגר נכשלה: {ex.Message}";
        }
    }

    private void DiagnosticToolsSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (DiagnosticToolsItems is null) return;
        var query = DiagnosticToolsSearchBox.Text.Trim();
        DiagnosticToolsItems.ItemsSource = string.IsNullOrWhiteSpace(query)
            ? _currentDiagnosticToolSet
            : _currentDiagnosticToolSet.Where(tool => $"{tool.Name} {tool.Category} {tool.Description} {tool.Notes} {string.Join(" ", tool.ScenarioIds)}".Contains(query, StringComparison.CurrentCultureIgnoreCase)).ToList();
    }

    private void OpenDiagnosticTool_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: DiagnosticToolDefinition tool }) return;
        try
        {
            if (tool.LaunchKind == "CopyCommand")
            {
                Clipboard.SetText(tool.Target);
                DiagnosticToolsStatusText.Text = $"הפקודה של {tool.Name} הועתקה בלבד; WinPilot לא הריץ אותה.";
                return;
            }
            if (tool.LaunchKind == "External")
            {
                Process.Start(new ProcessStartInfo(tool.Target) { UseShellExecute = true });
                return;
            }
            if (tool.LaunchKind != "Open")
            {
                ShowThemedDialog("הכלי אינו מופעל ישירות", "הפקודה זמינה להעתקה בלבד כדי שתוכל לבדוק אותה לפני ההרצה.");
                return;
            }
            var (file, arguments) = tool.Target switch
            {
                "perfmon /rel" => ("perfmon.exe", "/rel"),
                "eventvwr.msc" => ("eventvwr.msc", ""),
                "devmgmt.msc" => ("devmgmt.msc", ""),
                "services.msc" => ("services.msc", ""),
                "taskschd.msc" => ("taskschd.msc", ""),
                "wf.msc" => ("wf.msc", ""),
                "perfmon.exe" => ("perfmon.exe", ""),
                "resmon.exe" => ("resmon.exe", ""),
                "ms-settings:windowsdefender" => ("ms-settings:windowsdefender", ""),
                "ms-settings:troubleshoot" => ("ms-settings:troubleshoot", ""),
                "ms-settings:windowsupdate" => ("ms-settings:windowsupdate", ""),
                "msinfo32.exe" => ("msinfo32.exe", ""),
                "dxdiag.exe" => ("dxdiag.exe", ""),
                "mdsched.exe" => ("mdsched.exe", ""),
                "ms-settings:activation" => ("ms-settings:activation", ""),
                "ms-settings:bluetooth" => ("ms-settings:bluetooth", ""),
                "ms-settings:sound" => ("ms-settings:sound", ""),
                "ms-settings:printers" => ("ms-settings:printers", ""),
                "ms-settings:privacy-webcam" => ("ms-settings:privacy-webcam", ""),
                "ms-settings:search" => ("ms-settings:search", ""),
                "ms-settings:storagesense" => ("ms-settings:storagesense", ""),
                "ms-settings:devices" => ("ms-settings:devices", ""),
                _ => throw new InvalidOperationException("יעד הפעלה אינו מאושר.")
            };
            if (tool.MayChangeSystem && MessageBox.Show(this, tool.Notes + Environment.NewLine + Environment.NewLine + "להמשיך לפתיחת הכלי?", "אישור פתיחת כלי אבחון", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            Process.Start(new ProcessStartInfo(file) { Arguments = arguments, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ShowThemedDialog("לא ניתן לפתוח את הכלי", ex.Message);
        }
    }

    private void HiddenNav_Click(object sender, RoutedEventArgs e) => ShowPage(HiddenPage, "הגדרות ויכולות נסתרות");

    private void WindowsNav_Click(object sender, RoutedEventArgs e)
    {
        FindingsSearchBox.Text = string.Empty;
        ShowPage(DiscoveryPage, "ניהול Windows · תמונת מצב");
    }

    private void CommandsNav_Click(object sender, RoutedEventArgs e)
    {
        HiddenCategoryFilter.SelectedItem = "פקודות מערכת";
        HiddenSearchBox.Text = string.Empty;
        ShowPage(HiddenPage, "פקודות מערכת");
    }

    private void RegistryNav_Click(object sender, RoutedEventArgs e)
    {
        FindingsSearchBox.Text = "Registry";
        ShowPage(DiscoveryPage, "סריקה עמוקה · Registry");
        _ = RunScanAsync(deepScan: true);
    }

    private void ServicesNav_Click(object sender, RoutedEventArgs e)
    {
        FindingsSearchBox.Text = "שירותים";
        ShowPage(DiscoveryPage, "שירותים ותהליכים");
    }

    private void MonitorNav_Click(object sender, RoutedEventArgs e)
    {
        FindingsSearchBox.Text = "תהליכים";
        ShowPage(DiscoveryPage, "ניטור · תהליכים");
    }

    private void AutomationNav_Click(object sender, RoutedEventArgs e) =>
        ShowPlannedFeature("בונה אוטומציות", "השלב הבא יהיה בניית רצפים של פעולות, תנאים, טריגרים ואימות תוצאות.");

    private void HistoryNav_Click(object sender, RoutedEventArgs e) =>
        ShowPlannedFeature("היסטוריית ביצוע", "היסטוריית פעולות תתווסף יחד עם מנוע הביצוע, כולל תוצאה, זמן, פרטים ואפשרות שחזור כשקיימת.");

    private void BackupNav_Click(object sender, RoutedEventArgs e) =>
        ShowPlannedFeature("גיבוי ושחזור", "המודול יתמוך בגיבוי נקודתי של הגדרות לפני שינוי, ובשחזור רק כאשר קיימת דרך בטוחה ומאומתת.");

    private void SettingsNav_Click(object sender, RoutedEventArgs e) =>
        ShowPlannedFeature("הגדרות WinPilot", "כאן יוגדרו שפה, מראה, רמת פירוט, התנהגות הסריקה והגדרות פרטיות.");

    private void ShowPlannedFeature(string title, string description) =>
        ShowThemedDialog(title, description + Environment.NewLine + Environment.NewLine + "המסך עדיין בפיתוח; הוא לא מציג יכולת שעדיין אינה קיימת.");

    private void ShowPage(UIElement page, string title)
    {
        DashboardPage.Visibility = Visibility.Collapsed;
        DiscoveryPage.Visibility = Visibility.Collapsed;
        DiagnosticPage.Visibility = Visibility.Collapsed;
        HiddenPage.Visibility = Visibility.Collapsed;
        page.Visibility = Visibility.Visible;
        BreadcrumbText.Text = $"WinPilot  ›  {title}";
    }

    private async void ScanButton_Click(object sender, RoutedEventArgs e) => await RunScanAsync(deepScan: false);

    private async void DeepScanButton_Click(object sender, RoutedEventArgs e) => await RunScanAsync(deepScan: true);

    private async Task RunScanAsync(bool deepScan)
    {
        ScanButton.IsEnabled = false;
        DeepScanButton.IsEnabled = false;
        ExportFindingsButton.IsEnabled = false;
        ScanButton.Content = deepScan ? "סריקה מלאה" : "סורק...";
        DeepScanButton.Content = deepScan ? "סורק לעומק..." : "סריקה עמוקה";
        ScanStatusText.Text = deepScan
            ? "סריקה עמוקה: בנוסף למידע הרגיל נבדקים גם מיקומי Registry, מדיניות, תוכנות ויכולות Windows."
            : "אוסף מידע ממקורות Windows. הסריקה עשויה להימשך מעט זמן...";
        _findings.Clear();

        try
        {
            var results = await _discoveryService.ScanAsync(deepScan);
            foreach (var finding in results)
                _findings.Add(finding);

            _findingsView.Refresh();
            RefreshSuggestedActions();
            ExportFindingsButton.IsEnabled = _findings.Count > 0;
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
            DeepScanButton.IsEnabled = true;
            ScanButton.Content = "סריקה מלאה";
            DeepScanButton.Content = "סריקה עמוקה";
        }
    }

    private void RefreshSuggestions_Click(object sender, RoutedEventArgs e) => RefreshSuggestedActions();

    private void RefreshSuggestedActions()
    {
        if (SuggestedActionsItems is null || SuggestionsEmptyText is null)
            return;

        var suggestions = _actionAdvisor.GetSuggestions(_findings);
        SuggestedActionsItems.ItemsSource = suggestions;
        SuggestionsEmptyText.Visibility = suggestions.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OpenSuggestedAction_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string target } || string.IsNullOrWhiteSpace(target))
            return;

        try
        {
            if (target.StartsWith("ms-settings:", StringComparison.OrdinalIgnoreCase))
                Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            else if (target is "services.msc" or "resmon")
                Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            else
                ShowThemedDialog("פתיחה לא זמינה", "היעד אינו ברשימת הכלים המאושרים לפתיחה. לא בוצעה פקודה.");
        }
        catch (Exception ex)
        {
            ShowThemedDialog("לא ניתן לפתוח את ההגדרה", ex.Message);
        }
    }

    private void ExportFindings_Click(object sender, RoutedEventArgs e)
    {
        if (_findings.Count == 0)
            return;

        var dialog = new SaveFileDialog
        {
            Title = "ייצוא תוצאות סריקה",
            Filter = "קובץ JSON (*.json)|*.json",
            FileName = $"WinPilot-Scan-{DateTime.Now:yyyyMMdd-HHmm}.json",
            DefaultExt = ".json",
            AddExtension = true
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            var export = new
            {
                ExportedAt = DateTimeOffset.Now,
                Application = "WinPilot",
                Findings = _findings.ToArray()
            };
            var json = JsonSerializer.Serialize(export, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(dialog.FileName, json, System.Text.Encoding.UTF8);
            BreadcrumbText.Text = "WinPilot  ›  תוצאות הסריקה יוצאו";
        }
        catch (Exception ex)
        {
            ShowThemedDialog("ייצוא נכשל", ex.Message);
        }
    }

    private bool FilterFinding(object item)
    {
        if (item is not DiscoveryFinding finding)
            return false;

        var query = FindingsSearchBox?.Text?.Trim();
        if (string.IsNullOrWhiteSpace(query))
            return true;

        return finding.Category.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
               finding.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
               finding.Value.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
               finding.Source.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
               finding.Details.Contains(query, StringComparison.CurrentCultureIgnoreCase);
    }

    private void FindingsSearchBox_TextChanged(object sender, TextChangedEventArgs e) => _findingsView.Refresh();

    private void HiddenSearchBox_TextChanged(object sender, TextChangedEventArgs e) => RefreshHiddenCapabilities();

    private void HiddenCategoryFilter_SelectionChanged(object sender, SelectionChangedEventArgs e) => RefreshHiddenCapabilities();

    private void RefreshHiddenCapabilities()
    {
        if (HiddenCapabilitiesItems is null || HiddenCategoryFilter is null || HiddenSearchBox is null)
            return;

        var query = HiddenSearchBox.Text.Trim();
        var category = HiddenCategoryFilter.SelectedItem as string;

        HiddenCapabilitiesItems.ItemsSource = _allCapabilities.Where(item =>
            (string.IsNullOrWhiteSpace(category) || category == "כל הקטגוריות" || item.Category == category) &&
            (string.IsNullOrWhiteSpace(query) ||
             item.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
             item.Description.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
             item.Category.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
             item.Mechanism.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
             item.CommandOrUri.Contains(query, StringComparison.CurrentCultureIgnoreCase)))
            .ToList();
    }

    private void OpenCapability_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string target } || string.IsNullOrWhiteSpace(target))
            return;

        try
        {
            if (target.StartsWith("ms-settings:", StringComparison.OrdinalIgnoreCase))
                Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            else if (target.StartsWith("shell:", StringComparison.OrdinalIgnoreCase))
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{target}\"") { UseShellExecute = true });
            else
                ShowThemedDialog("לא ניתן לפתוח ישירות", "הפריט הזה הוא פקודה או קיצור מקשים. אפשר להעתיק אותו ולהפעיל באופן ידני.");
        }
        catch (Exception ex)
        {
            ShowThemedDialog("לא ניתן לפתוח את היכולת", ex.Message);
        }
    }

    private void CopyCapability_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string value } && !string.IsNullOrWhiteSpace(value))
        {
            try
            {
                Clipboard.SetText(value);
                BreadcrumbText.Text = "WinPilot  ›  הועתק ללוח";
            }
            catch (Exception ex)
            {
                ShowThemedDialog("לא ניתן להעתיק", ex.Message);
            }
        }
    }

    private static bool IsRunningAsAdministrator()
    {
        if (!OperatingSystem.IsWindows())
            return false;

        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            // If the current token cannot be inspected, fail closed.
            return false;
        }
    }

    private void RunAction_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string actionId })
            return;

        var action = ActionCatalog.GetStarterActions()
            .FirstOrDefault(item => item.Id == actionId);

        if (action is null)
            return;

        var preflight = _preflightService.Evaluate(action, IsRunningAsAdministrator());
        if (!preflight.CanProceed || preflight.RequiresConfirmation)
        {
            ShowThemedDialog("הפעולה אינה מוכנה להפעלה", preflight.Message);
            return;
        }

        if (action.SettingsUri is null)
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
        var lines = ActionCatalog.GetStarterActions().Select(action =>
        {
            var check = _preflightService.Evaluate(action, isAdministrator: false);
            var status = check.Readiness switch
            {
                ActionReadiness.Ready => "מוכנה · פתיחת הגדרות",
                ActionReadiness.ConfirmationRequired => "ממתינה לאישור",
                ActionReadiness.AdministratorRequired => "דורשת מנהל",
                ActionReadiness.NotImplemented => "עדיין בפיתוח",
                ActionReadiness.Unsupported => "לא נתמכת",
                ActionReadiness.Unavailable => "לא זמינה",
                ActionReadiness.Unknown => "טרם נבדקה",
                _ => "דורשת בדיקה"
            };
            return $"• {action.Name} [{status}] — {action.Description}{Environment.NewLine}  {check.Message}";
        });
        ShowThemedDialog("ספריית הפעולות ובדיקת מוכנות", string.Join(Environment.NewLine + Environment.NewLine, lines));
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

using WinPilot.Core.Models;

namespace WinPilot.Core.Services;

/// <summary>
/// Initial built-in catalog. Actions are metadata only until an executor is registered.
/// </summary>
public static class ActionCatalog
{
    public static IReadOnlyList<ActionDefinition> GetStarterActions() =>
    [
        new(
            "settings.display",
            "הגדרות תצוגה",
            "פתיחת עמוד התצוגה של Windows.",
            "תצוגה",
            ActionRisk.ReadOnly,
            ActionAvailability.Available,
            "ms-settings:display"),
        new(
            "settings.bluetooth",
            "Bluetooth",
            "פתיחת הגדרות Bluetooth.",
            "התקנים",
            ActionRisk.ReadOnly,
            ActionAvailability.Available,
            "ms-settings:bluetooth"),
        new(
            "settings.network",
            "רשת ואינטרנט",
            "פתיחת הגדרות הרשת.",
            "רשת",
            ActionRisk.ReadOnly,
            ActionAvailability.Available,
            "ms-settings:network-status"),
        new(
            "system.flush-dns",
            "ניקוי מטמון DNS",
            "ניקוי מטמון DNS המקומי. יתווסף מנגנון ביצוע מאובטח בשלב הבא.",
            "רשת",
            ActionRisk.Low,
            ActionAvailability.NotImplemented,
            RequiresConfirmation: true),
        new(
            "system.restart-explorer",
            "הפעלה מחדש של Explorer",
            "הפעלה מחדש של מעטפת שולחן העבודה. יתווסף מנגנון ביצוע בשלב הבא.",
            "מערכת",
            ActionRisk.Moderate,
            ActionAvailability.NotImplemented,
            RequiresConfirmation: true)
    ];
}

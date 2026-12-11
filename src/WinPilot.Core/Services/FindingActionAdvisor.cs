using WinPilot.Core.Models;

namespace WinPilot.Core.Services;

/// <summary>
/// Produces conservative, read-only navigation suggestions from discovery findings.
/// A suggestion is not proof that a feature is present or that a change is safe.
/// </summary>
public sealed class FindingActionAdvisor
{
    public IReadOnlyList<SuggestedAction> GetSuggestions(IEnumerable<DiscoveryFinding> findings)
    {
        var items = findings.ToArray();
        var suggestions = new Dictionary<string, SuggestedAction>(StringComparer.OrdinalIgnoreCase);

        void Add(string id, string name, string description, string reason, string target, string category) =>
            suggestions.TryAdd(id, new SuggestedAction(id, name, description, reason, target, category));

        bool Has(params string[] terms) => items.Any(f =>
            terms.Any(term =>
                f.Category.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                f.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                f.Source.Contains(term, StringComparison.OrdinalIgnoreCase)));

        if (Has("שירות", "service"))
            Add("inspect.services", "ניהול שירותים", "פתיחת מסוף השירותים המובנה של Windows.", "נמצאו ממצאים הקשורים לשירותי Windows. המסוף מאפשר לבדוק אותם; לא מתבצע שינוי.", "services.msc", "אבחון");

        if (Has("תהליך", "process", "CPU", "זיכרון"))
            Add("inspect.resources", "צג משאבים", "פתיחת ניטור CPU, זיכרון, דיסק ורשת.", "נמצאו תהליכים או נתוני משאבים שכדאי לבדוק.", "resmon", "אבחון");

        if (Has("רשת", "network", "DNS", "מתאם"))
            Add("inspect.network", "הגדרות רשת", "פתיחת הגדרות הרשת של Windows.", "נמצאו ממצאים הקשורים לרשת או ל-DNS.", "ms-settings:network-status", "הגדרות");

        if (Has("Firewall", "חומת אש"))
            Add("inspect.firewall", "חומת האש", "פתיחת הגדרות חומת האש ב-Windows Security.", "נמצאו נתוני פרופילי חומת אש. פתיחת המסך אינה משנה אותם.", "ms-settings:windowsdefender", "אבטחה");

        if (Has("Defender", "אבטחה", "TPM", "Secure Boot", "BitLocker"))
            Add("inspect.security", "אבטחת Windows", "פתיחת מרכז אבטחת Windows.", "נמצאו נתוני אבטחה, הגנה או הצפנה שכדאי לעיין בהם.", "ms-settings:windowsdefender", "אבטחה");

        if (Has("אתחול", "Startup"))
            Add("inspect.startup", "אפליקציות אתחול", "פתיחת ניהול האפליקציות שעולות עם Windows.", "נמצאו רשומות אתחול; אפשר לבדוק אותן לפני כל החלטה.", "ms-settings:startupapps", "מערכת");

        if (Has("אחסון", "דיסק", "LogicalDisk", "Storage"))
            Add("inspect.storage", "אחסון", "פתיחת הגדרות האחסון.", "נמצאו נתוני דיסקים או נפח אחסון.", "ms-settings:storagesense", "מערכת");

        if (Has("נגישות", "Accessibility"))
            Add("inspect.accessibility", "הגדרות נגישות", "פתיחת הגדרות הנגישות של Windows.", "נמצאו הגדרות או רכיבי נגישות.", "ms-settings:easeofaccess", "נגישות");

        if (Has("Registry", "רישום"))
            Add("inspect.registry", "עיון בממצאי Registry", "הממצאים מוצגים בטבלת הסריקה. בשלב זה WinPilot אינו פותח או משנה ערכי Registry מתוך ההמלצה.", "הסריקה העמוקה כללה מיקומי Registry.", "", "אבחון");

        return suggestions.Values.OrderBy(x => x.Category).ThenBy(x => x.Name).ToArray();
    }
}

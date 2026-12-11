namespace WinPilot.Core.Models;

public sealed record HiddenCapability(
    string Id,
    string Name,
    string Description,
    string Category,
    string Mechanism,
    string CommandOrUri,
    string Support,
    string Risk,
    bool RequiresAdministrator = false);

public static class HiddenCapabilityCatalog
{
    public static IReadOnlyList<HiddenCapability> All { get; } =
    [
        new("hidden.display.settings", "פתיחת הגדרות תצוגה", "פתיחת עמוד התצוגה ישירות, בלי לנווט בתפריטים.", "קיצורי מערכת", "Settings URI", "ms-settings:display", "Windows 10/11", "נמוכה"),
        new("hidden.startup.settings", "ניהול אפליקציות אתחול", "מעבר ישיר לעמוד אפליקציות האתחול.", "קיצורי מערכת", "Settings URI", "ms-settings:startupapps", "Windows 11; בחלק מגרסאות Windows 10", "נמוכה"),
        new("hidden.sound.settings", "הגדרות שמע", "פתיחת עמוד הגדרות הקול.", "קיצורי מערכת", "Settings URI", "ms-settings:sound", "Windows 10/11", "נמוכה"),
        new("hidden.apps.features", "תכונות Windows", "פתיחת ניהול רכיבים ותכונות אופציונליות.", "קיצורי מערכת", "Settings URI", "ms-settings:optionalfeatures", "Windows 10/11", "נמוכה"),
        new("hidden.godmode", "תיקיית כל המשימות (God Mode)", "יצירת תיקייה שמרכזת קישורי משימות מערכת זמינים.", "תפריטים מיוחדים", "Shell folder", "GodMode.{ED7BA470-8E54-465E-825C-99712043E01C}", "Windows Vista ומעלה; התוכן משתנה לפי מערכת", "נמוכה"),
        new("hidden.powercfg.report", "דוח אבחון אנרגיה", "הפקת דוח אבחון של בעיות יעילות וצריכת חשמל.", "פקודות מערכת", "PowerCfg", "powercfg /energy", "Windows 10/11", "נמוכה"),
        new("hidden.systeminfo", "דוח מידע מערכת", "הצגת מידע מפורט על מערכת ההפעלה והחומרה.", "פקודות מערכת", "System command", "systeminfo", "Windows 10/11", "נמוכה"),
        new("hidden.accessibility.keyboard", "קיצורי מקלדת לנגישות", "הגדרות Sticky Keys, Filter Keys ו-Toggle Keys וקיצורי ההפעלה שלהן.", "Accessibility", "Windows accessibility settings", "ms-settings:easeofaccess-keyboard", "Windows 10/11; שמות העמודים עשויים להשתנות", "נמוכה"),
        new("hidden.dev.features", "הגדרות למפתחים", "פתיחת אפשרויות מפתחים, כולל הגדרות התקנה וניפוי שגיאות.", "קיצורי מערכת", "Settings URI", "ms-settings:developers", "Windows 10/11", "בינונית")
    ];
}

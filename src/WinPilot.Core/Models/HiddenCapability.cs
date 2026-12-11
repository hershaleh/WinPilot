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
    bool RequiresAdministrator = false)
{
    public bool CanOpen =>
        CommandOrUri.StartsWith("ms-settings:", StringComparison.OrdinalIgnoreCase) ||
        CommandOrUri.StartsWith("shell:", StringComparison.OrdinalIgnoreCase);
}

public static class HiddenCapabilityCatalog
{
    public static IReadOnlyList<HiddenCapability> All { get; } =
    [
        // Direct Windows Settings pages
        new("settings.display", "הגדרות תצוגה", "פתיחת עמוד התצוגה ישירות.", "קיצורי הגדרות", "Settings URI", "ms-settings:display", "Windows 10/11", "נמוכה"),
        new("settings.nightlight", "תאורת לילה", "פתיחת הגדרות תאורת לילה.", "קיצורי הגדרות", "Settings URI", "ms-settings:nightlight", "Windows 10/11", "נמוכה"),
        new("settings.graphics", "הגדרות גרפיקה", "ניהול העדפות גרפיקה לאפליקציות.", "קיצורי הגדרות", "Settings URI", "ms-settings:display-advancedgraphics", "Windows 10/11; תלוי גרסה", "נמוכה"),
        new("settings.sound", "הגדרות שמע", "פתיחת עמוד הקול והתקני השמע.", "קיצורי הגדרות", "Settings URI", "ms-settings:sound", "Windows 10/11", "נמוכה"),
        new("settings.bluetooth", "Bluetooth והתקנים", "פתיחת ניהול התקני Bluetooth.", "קיצורי הגדרות", "Settings URI", "ms-settings:bluetooth", "Windows 10/11", "נמוכה"),
        new("settings.startup", "אפליקציות אתחול", "ניהול אפליקציות שפועלות בעת הכניסה ל-Windows.", "קיצורי הגדרות", "Settings URI", "ms-settings:startupapps", "Windows 11; בחלק מגרסאות Windows 10", "נמוכה"),
        new("settings.optionalfeatures", "תכונות Windows", "פתיחת ניהול תכונות אופציונליות.", "קיצורי הגדרות", "Settings URI", "ms-settings:optionalfeatures", "Windows 10/11", "נמוכה"),
        new("settings.developers", "הגדרות למפתחים", "פתיחת אפשרויות מפתחים וניפוי שגיאות.", "קיצורי הגדרות", "Settings URI", "ms-settings:developers", "Windows 10/11; האפשרויות משתנות", "בינונית"),
        new("settings.storage", "אחסון", "פתיחת ניהול שטח האחסון.", "קיצורי הגדרות", "Settings URI", "ms-settings:storagesense", "Windows 10/11", "נמוכה"),
        new("settings.clipboard", "לוח העתקה", "פתיחת הגדרות היסטוריית הלוח וסנכרון.", "קיצורי הגדרות", "Settings URI", "ms-settings:clipboard", "Windows 10/11", "נמוכה"),
        new("settings.notifications", "התראות", "פתיחת הגדרות ההתראות.", "קיצורי הגדרות", "Settings URI", "ms-settings:notifications", "Windows 10/11", "נמוכה"),
        new("settings.focus", "מצב נא לא להפריע", "פתיחת הגדרות Focus ותקופות שקט.", "קיצורי הגדרות", "Settings URI", "ms-settings:quiethours", "תלוי גרסת Windows", "נמוכה"),
        new("settings.accessibility", "נגישות", "פתיחת מרכז הגדרות הנגישות.", "נגישות", "Settings URI", "ms-settings:easeofaccess", "Windows 10/11", "נמוכה"),
        new("settings.accessibility.keyboard", "נגישות – מקלדת", "Sticky Keys, Filter Keys, Toggle Keys וקיצורי מקלדת.", "נגישות", "Settings URI", "ms-settings:easeofaccess-keyboard", "Windows 10/11", "נמוכה"),
        new("settings.accessibility.mouse", "נגישות – עכבר", "הגדרות Mouse Keys ומצביע העכבר.", "נגישות", "Settings URI", "ms-settings:easeofaccess-mouse", "Windows 10/11", "נמוכה"),
        new("settings.accessibility.magnifier", "זכוכית מגדלת", "הגדרות Magnifier.", "נגישות", "Settings URI", "ms-settings:easeofaccess-magnifier", "Windows 10/11", "נמוכה"),
        new("settings.accessibility.narrator", "Narrator", "הגדרות קורא המסך המובנה.", "נגישות", "Settings URI", "ms-settings:easeofaccess-narrator", "Windows 10/11", "נמוכה"),
        new("settings.privacy", "פרטיות", "פתיחת הגדרות הפרטיות והרשאות האפליקציות.", "קיצורי הגדרות", "Settings URI", "ms-settings:privacy", "Windows 10/11; תתי-העמודים משתנים", "נמוכה"),
        new("settings.network", "רשת ואינטרנט", "פתיחת הגדרות הרשת.", "קיצורי הגדרות", "Settings URI", "ms-settings:network-status", "Windows 10/11", "נמוכה"),
        new("settings.windowsupdate", "Windows Update", "פתיחת הגדרות העדכונים.", "קיצורי הגדרות", "Settings URI", "ms-settings:windowsupdate", "Windows 10/11", "נמוכה"),
        new("settings.appsfeatures", "אפליקציות מותקנות", "פתיחת רשימת האפליקציות והאפשרויות לניהולן.", "קיצורי הגדרות", "Settings URI", "ms-settings:appsfeatures", "Windows 10/11", "נמוכה"),
        new("settings.defaultapps", "אפליקציות ברירת מחדל", "בחירת אפליקציות ברירת מחדל לסוגי קבצים ופעולות.", "קיצורי הגדרות", "Settings URI", "ms-settings:defaultapps", "Windows 11 עדכני; תלוי גרסה", "נמוכה"),
        new("settings.volume", "מערבל עוצמת קול", "ניהול עוצמת הקול לפי אפליקציה.", "קיצורי הגדרות", "Settings URI", "ms-settings:apps-volume", "Windows 10/11", "נמוכה"),
        new("settings.sounddevices", "התקני שמע", "ניהול התקני קלט ופלט של שמע.", "קיצורי הגדרות", "Settings URI", "ms-settings:sound-devices", "Windows 10/11; תלוי גרסה", "נמוכה"),
        new("settings.wifi", "הגדרות Wi-Fi", "פתיחת הגדרות הרשת האלחוטית.", "קיצורי הגדרות", "Settings URI", "ms-settings:network-wifi", "רק במכשיר עם מתאם Wi-Fi", "נמוכה"),
        new("settings.ethernet", "הגדרות Ethernet", "פתיחת הגדרות חיבור רשת קווי.", "קיצורי הגדרות", "Settings URI", "ms-settings:network-ethernet", "Windows 10/11", "נמוכה"),
        new("settings.vpn", "הגדרות VPN", "פתיחת ניהול חיבורי VPN.", "קיצורי הגדרות", "Settings URI", "ms-settings:network-vpn", "Windows 10/11", "נמוכה"),
        new("settings.proxy", "שרת Proxy", "פתיחת הגדרות Proxy של Windows.", "קיצורי הגדרות", "Settings URI", "ms-settings:network-proxy", "Windows 10/11", "נמוכה"),
        new("settings.printers", "מדפסות וסורקים", "פתיחת ניהול מדפסות וסורקים.", "קיצורי הגדרות", "Settings URI", "ms-settings:printers", "Windows 10/11", "נמוכה"),
        new("settings.camera", "הגדרות מצלמה", "פתיחת הגדרות המצלמה והתקן המצלמה.", "קיצורי הגדרות", "Settings URI", "ms-settings:camera", "Windows 11; תלוי חומרה וגרסה", "נמוכה"),
        new("settings.privacy.camera", "הרשאות מצלמה", "ניהול גישת אפליקציות למצלמה.", "פרטיות", "Settings URI", "ms-settings:privacy-webcam", "Windows 10/11", "נמוכה"),
        new("settings.privacy.microphone", "הרשאות מיקרופון", "ניהול גישת אפליקציות למיקרופון.", "פרטיות", "Settings URI", "ms-settings:privacy-microphone", "Windows 10/11", "נמוכה"),
        new("settings.privacy.location", "הרשאות מיקום", "ניהול גישת אפליקציות למיקום.", "פרטיות", "Settings URI", "ms-settings:privacy-location", "Windows 10/11", "נמוכה"),
        new("settings.themes", "ערכות נושא", "פתיחת ניהול ערכות נושא של Windows.", "התאמה אישית", "Settings URI", "ms-settings:themes", "Windows 10/11", "נמוכה"),
        new("settings.taskbar", "הגדרות שורת המשימות", "פתיחת הגדרות שורת המשימות.", "התאמה אישית", "Settings URI", "ms-settings:taskbar", "Windows 10/11", "נמוכה"),
        new("settings.background", "רקע שולחן העבודה", "פתיחת בחירת רקע.", "התאמה אישית", "Settings URI", "ms-settings:personalization-background", "Windows 10/11", "נמוכה"),
        new("settings.colors", "צבעים והתאמה אישית", "פתיחת הגדרות צבעים ומצב בהיר/כהה.", "התאמה אישית", "Settings URI", "ms-settings:personalization-colors", "Windows 10/11", "נמוכה"),
        new("settings.multitasking", "ריבוי משימות", "הגדרות Snap ופריסות חלונות.", "קיצורי הגדרות", "Settings URI", "ms-settings:multitasking", "Windows 10/11", "נמוכה"),
        new("settings.about", "אודות המחשב", "פתיחת פרטי המכשיר ומערכת ההפעלה.", "קיצורי הגדרות", "Settings URI", "ms-settings:about", "Windows 10/11", "נמוכה"),
        new("settings.power", "צריכת חשמל ושינה", "פתיחת הגדרות חשמל ומצב שינה.", "קיצורי הגדרות", "Settings URI", "ms-settings:powersleep", "Windows 10/11", "נמוכה"),
        new("settings.date", "תאריך ושעה", "פתיחת הגדרות התאריך, השעה ואזור הזמן.", "קיצורי הגדרות", "Settings URI", "ms-settings:dateandtime", "Windows 10/11", "נמוכה"),
        new("settings.recovery", "שחזור מערכת", "פתיחת אפשרויות השחזור של Windows.", "קיצורי הגדרות", "Settings URI", "ms-settings:recovery", "Windows 10/11", "בינונית"),
        new("settings.security", "אבטחת Windows", "פתיחת מרכז האבטחה של Windows.", "אבטחה", "Settings URI", "ms-settings:windowsdefender", "Windows 10/11", "נמוכה"),
        new("settings.signin", "אפשרויות כניסה", "ניהול PIN, Windows Hello ואפשרויות כניסה.", "קיצורי הגדרות", "Settings URI", "ms-settings:signinoptions", "Windows 10/11; תלוי חומרה", "נמוכה"),
        new("settings.activation", "הפעלת Windows", "פתיחת מצב ההפעלה והרישוי של Windows.", "קיצורי הגדרות", "Settings URI", "ms-settings:activation", "Windows 10/11", "נמוכה"),
        new("settings.troubleshoot", "פתרון בעיות", "פתיחת פותרי הבעיות הזמינים.", "קיצורי הגדרות", "Settings URI", "ms-settings:troubleshoot", "Windows 10/11; משתנה לפי גרסה", "נמוכה"),
        new("settings.disks", "דיסקים ואמצעי אחסון", "פתיחת ניהול דיסקים ואמצעי אחסון ב-Settings.", "קיצורי הגדרות", "Settings URI", "ms-settings:disksandvolumes", "Windows 10/11; תלוי גרסה", "בינונית"),
        new("settings.fonts", "גופנים", "פתיחת ניהול הגופנים.", "התאמה אישית", "Settings URI", "ms-settings:fonts", "Windows 10/11", "נמוכה"),
        new("settings.typing", "הקלדה", "הגדרות הצעות טקסט, תיקון אוטומטי והקלדה.", "קיצורי הגדרות", "Settings URI", "ms-settings:typing", "Windows 10/11", "נמוכה"),

        // Shell namespace shortcuts
        new("shell.startup", "תיקיית אתחול אישית", "פתיחת תיקיית קיצורי האתחול של המשתמש הנוכחי.", "תיקיות מערכת", "Shell namespace", "shell:startup", "Windows 10/11", "נמוכה"),
        new("shell.commonstartup", "תיקיית אתחול לכל המשתמשים", "פתיחת תיקיית האתחול המשותפת.", "תיקיות מערכת", "Shell namespace", "shell:common startup", "Windows 10/11; הרשאות עשויות להידרש", "נמוכה"),
        new("shell.appsfolder", "כל האפליקציות", "פתיחת תצוגת האפליקציות הרשומות ב-Shell.", "תיקיות מערכת", "Shell namespace", "shell:appsfolder", "Windows 10/11", "נמוכה"),
        new("shell.sendto", "תפריט שלח אל", "פתיחת תיקיית SendTo שמרחיבה את תפריט ההקשר.", "תיקיות מערכת", "Shell namespace", "shell:sendto", "Windows 10/11", "נמוכה"),
        new("shell.recent", "פריטים אחרונים", "פתיחת תיקיית הקבצים האחרונים.", "תיקיות מערכת", "Shell namespace", "shell:recent", "Windows 10/11", "נמוכה"),
        new("shell.fonts", "גופנים", "פתיחת תיקיית הגופנים.", "תיקיות מערכת", "Shell namespace", "shell:fonts", "Windows 10/11", "נמוכה"),
        new("shell.downloads", "הורדות", "פתיחת תיקיית ההורדות של המשתמש.", "תיקיות מערכת", "Shell namespace", "shell:downloads", "Windows 10/11", "נמוכה"),
        new("shell.recyclebin", "סל המחזור", "פתיחת סל המחזור.", "תיקיות מערכת", "Shell namespace", "shell:RecycleBinFolder", "Windows 10/11", "נמוכה"),

        // Built-in tools and console commands
        new("tool.systeminfo", "מידע מערכת", "דוח טקסטואלי על מערכת ההפעלה והחומרה.", "כלי מערכת", "CMD", "systeminfo", "Windows 10/11", "נמוכה"),
        new("tool.msinfo32", "מידע מערכת מתקדם", "פתיחת System Information עם פרטי חומרה, רכיבים וסביבת תוכנה.", "כלי מערכת", "System utility", "msinfo32", "Windows 10/11", "נמוכה"),
        new("tool.dxdiag", "אבחון DirectX", "פתיחת כלי האבחון של DirectX והתקני התצוגה והשמע.", "כלי מערכת", "System utility", "dxdiag", "Windows 10/11", "נמוכה"),
        new("tool.resmon", "צג משאבים", "ניטור מפורט של CPU, זיכרון, דיסק ורשת.", "כלי מערכת", "System utility", "resmon", "Windows 10/11", "נמוכה"),
        new("tool.perfmon", "צג ביצועים", "פתיחת כלי ניטור הביצועים והיסטוריית האמינות.", "כלי מערכת", "System utility", "perfmon /rel", "Windows 10/11", "נמוכה"),
        new("tool.services", "מסוף שירותים", "פתיחת מסוף ניהול השירותים.", "כלי מערכת", "MMC snap-in", "services.msc", "Windows 10/11", "נמוכה"),
        new("tool.taskschd", "מתזמן המשימות", "פתיחת Task Scheduler לניהול טריגרים ומשימות.", "כלי מערכת", "MMC snap-in", "taskschd.msc", "Windows 10/11", "נמוכה"),
        new("tool.eventvwr", "מציג האירועים", "פתיחת יומני Windows לאבחון תקלות.", "כלי מערכת", "MMC snap-in", "eventvwr.msc", "Windows 10/11", "נמוכה"),
        new("tool.devmgmt", "מנהל ההתקנים", "פתיחת Device Manager.", "כלי מערכת", "MMC snap-in", "devmgmt.msc", "Windows 10/11", "נמוכה"),
        new("tool.diskmgmt", "ניהול דיסקים", "פתיחת Disk Management. שינוי מחיצות עלול לגרום לאובדן נתונים.", "כלי מערכת", "MMC snap-in", "diskmgmt.msc", "Windows 10/11", "בינונית"),
        new("tool.firewall", "חומת האש המתקדמת", "פתיחת Windows Defender Firewall with Advanced Security.", "כלי מערכת", "MMC snap-in", "wf.msc", "Windows 10/11", "בינונית"),
        new("tool.gpedit", "עורך המדיניות הקבוצתית", "פתיחת Local Group Policy Editor אם זמין במהדורה.", "כלי מערכת", "MMC snap-in", "gpedit.msc", "בעיקר Pro, Enterprise ו-Education", "בינונית"),
        new("tool.optionalfeatures", "הפעלת תכונות Windows", "פתיחת חלונית התכונות הישנה של Windows.", "כלי מערכת", "Control Panel", "optionalfeatures.exe", "Windows 10/11", "בינונית"),
        new("tool.powercfg.energy", "דוח יעילות אנרגיה", "יצירת דוח אבחון powercfg בתיקייה הנוכחית של המסוף.", "פקודות מערכת", "PowerCfg", "powercfg /energy", "Windows 10/11; מומלץ להריץ במסוף מנהל", "נמוכה"),
        new("tool.powercfg.battery", "דוח סוללה", "יצירת דוח Battery Report במחשבים עם סוללה.", "פקודות מערכת", "PowerCfg", "powercfg /batteryreport", "מחשבים ניידים עם סוללה", "נמוכה"),
        new("tool.getcomputerinfo", "מידע מערכת ב-PowerShell", "איסוף פרטי Windows, BIOS, זיכרון ותצורת מערכת.", "פקודות מערכת", "PowerShell", "Get-ComputerInfo", "Windows PowerShell 5.1 ומעלה", "נמוכה"),
        new("tool.getpnpdevice", "רשימת התקנים", "הצגת התקני Plug and Play ומצבם.", "פקודות מערכת", "PowerShell", "Get-PnpDevice", "Windows 10/11; מודול PnpDevice", "נמוכה"),
        new("tool.getnetadapter", "מתאמי רשת", "הצגת מתאמי הרשת, מצבם ומהירות הקישור.", "פקודות מערכת", "PowerShell", "Get-NetAdapter", "Windows 10/11; מודול NetAdapter", "נמוכה"),
        new("tool.getwindowsoptionalfeature", "תכונות Windows מותקנות", "הצגת תכונות Windows אופציונליות ומצבן.", "פקודות מערכת", "PowerShell DISM", "Get-WindowsOptionalFeature -Online", "Windows 10/11; עשוי לדרוש הרשאות", "נמוכה"),
        new("tool.vivetool.query", "בדיקת Feature IDs", "הצגת תצורת מזהי התכונות בכלי ViVeTool, אם מותקן.", "תכונות ניסיוניות", "ViVeTool", "vivetool /query", "דורש ViVeTool; קריאה בלבד", "נמוכה"),

        // Accessibility keyboard shortcuts
        new("access.narrator", "הפעלת Narrator", "קיצור מקלדת להפעלה או כיבוי של קורא המסך.", "קיצורי נגישות", "Keyboard shortcut", "Win + Ctrl + Enter", "Windows 10/11", "נמוכה"),
        new("access.magnifier", "הפעלת זכוכית מגדלת", "פתיחה והגדלה באמצעות Magnifier.", "קיצורי נגישות", "Keyboard shortcut", "Win + Plus (+)", "Windows 10/11", "נמוכה"),
        new("access.sticky", "הפעלת Sticky Keys", "לחיצה חמש פעמים על Shift פותחת את אפשרות Sticky Keys; ניתן לבטל את קיצור ההפעלה בהגדרות.", "קיצורי נגישות", "Keyboard shortcut", "Shift × 5", "Windows 10/11; תלוי בהגדרות הנגישות", "נמוכה"),
        new("access.filter", "הפעלת Filter Keys", "החזקה של Shift הימני למשך כשמונה שניות מפעילה את מסנן המקשים אם הקיצור מופעל.", "קיצורי נגישות", "Keyboard shortcut", "Right Shift · 8 seconds", "Windows 10/11; תלוי בהגדרות הנגישות", "נמוכה"),
        new("access.highcontrast", "ניגודיות גבוהה", "קיצור לפתיחת או החלפת ערכת ניגודיות גבוהה.", "קיצורי נגישות", "Keyboard shortcut", "Left Alt + Left Shift + Print Screen", "Windows 10/11; תלוי בהגדרות", "נמוכה"),

        // Special system folders and advanced features
        new("hidden.godmode", "תיקיית כל המשימות (God Mode)", "תיקייה מיוחדת שמרכזת קישורי משימות לוח הבקרה הזמינים במחשב.", "תפריטים מיוחדים", "Shell CLSID", "GodMode.{ED7BA470-8E54-465E-825C-99712043E01C}", "Windows Vista ומעלה; התוכן משתנה לפי מערכת", "נמוכה"),
        new("hidden.controlpanel", "לוח הבקרה הקלאסי", "פתיחת Control Panel גם כאשר חלק מהאפשרויות עברו לאפליקציית Settings.", "תפריטים מיוחדים", "System command", "control.exe", "Windows 10/11", "נמוכה"),
        new("hidden.cleanmgr", "ניקוי דיסק הקלאסי", "פתיחת Disk Cleanup במערכות שבהן הכלי עדיין זמין.", "כלי מערכת", "System utility", "cleanmgr.exe", "Windows 10/11; זמינות משתנה", "נמוכה"),
        new("hidden.registry.run", "מיקומי הפעלה אוטומטית ב-Registry", "מיקומי Run ו-RunOnce שבהם תוכנות עשויות להירשם להפעלה בכניסה למערכת.", "Registry", "Registry locations", "HKCU/HKLM\\Software\\Microsoft\\Windows\\CurrentVersion\\Run", "Windows 10/11", "בינונית"),
        new("hidden.accessibility.registry", "הגדרות נגישות ב-Registry", "ערכי תצורה של Sticky Keys, Filter Keys, Toggle Keys ו-Mouse Keys.", "Registry", "Registry locations", "HKCU\\Control Panel\\Accessibility", "Windows 10/11; הערכים תלויים בפרופיל", "בינונית"),
        new("hidden.policy.registry", "מדיניות Windows ב-Registry", "מיקומי מדיניות משתמש ומחשב שמנהלים התנהגות של רכיבי Windows.", "Registry", "Policy Registry", "HKLM/HKCU\\Software\\Policies\\Microsoft\\Windows", "Windows 10/11; חלק מהמדיניות תלוי במהדורה", "גבוהה")
    ];
}

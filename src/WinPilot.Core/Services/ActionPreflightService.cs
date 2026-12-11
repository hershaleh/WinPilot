using WinPilot.Core.Models;

namespace WinPilot.Core.Services;

/// <summary>
/// Performs a non-invasive preflight check. It never executes an action or requests elevation.
/// </summary>
public sealed class ActionPreflightService
{
    private static readonly HashSet<string> ApprovedSettingsUris = new(StringComparer.OrdinalIgnoreCase)
    {
        "ms-settings:display",
        "ms-settings:bluetooth",
        "ms-settings:network-status"
    };

    public ActionPreflightResult Evaluate(ActionDefinition action, bool isAdministrator)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (string.IsNullOrWhiteSpace(action.Id) || string.IsNullOrWhiteSpace(action.Name))
            return Result(ActionReadiness.InvalidDefinition, "הגדרת הפעולה חסרה מזהה או שם.", false);

        if (action.Availability == ActionAvailability.Unsupported)
            return Result(ActionReadiness.Unsupported, "הפעולה אינה נתמכת בסביבה הנוכחית.", false);

        if (action.Availability == ActionAvailability.Unavailable)
            return Result(ActionReadiness.Unavailable, "הפעולה אינה זמינה כרגע.", false);

        if (action.Availability == ActionAvailability.Unknown)
            return Result(ActionReadiness.Unknown, "מצב הזמינות לא נבדק. WinPilot לא יניח שהפעולה בטוחה או נתמכת.", false);

        if (action.Availability == ActionAvailability.NotImplemented)
            return Result(ActionReadiness.NotImplemented, "הפעולה עדיין לא מומשה ב-WinPilot; לא ניתן להפעיל אותה.", false);

        if (action.Availability == ActionAvailability.RequiresAdministrator && !isAdministrator)
            return Result(ActionReadiness.AdministratorRequired, "הפעולה דורשת הרשאות מנהל. WinPilot לא יבקש הרשאה בשלב הבדיקה.", false, requiresAdministrator: true);

        if (action.SettingsUri is null || !ApprovedSettingsUris.Contains(action.SettingsUri))
            return Result(ActionReadiness.NotImplemented, "יעד הפעולה אינו נמצא ברשימת היעדים המאושרים. היא מוצגת כפריט מידע בלבד.", false);

        var needsConfirmation = action.RequiresConfirmation || action.Risk is ActionRisk.Moderate or ActionRisk.High or ActionRisk.Critical;
        if (needsConfirmation)
            return Result(ActionReadiness.ConfirmationRequired, "נדרשת הצגת פרטי הפעולה ואישור מפורש לפני המשך.", false, requiresConfirmation: true);

        return Result(ActionReadiness.Ready, "הפעולה מוגדרת כפתיחת עמוד הגדרות בלבד; לא צפוי שינוי אוטומטי במערכת.", true);

        ActionPreflightResult Result(
            ActionReadiness readiness,
            string message,
            bool canProceed,
            bool requiresConfirmation = false,
            bool requiresAdministrator = false) =>
            new(action.Id, readiness, message, canProceed, requiresConfirmation, requiresAdministrator);
    }
}

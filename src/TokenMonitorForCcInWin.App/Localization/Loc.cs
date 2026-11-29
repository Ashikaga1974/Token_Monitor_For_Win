namespace TokenMonitorForCcInWin.App.Localization;

/// <summary>
/// Short static access to translations in code (view models, tray, messages):
/// <c>Loc.T("Dialog.Reset.Message")</c>.
/// </summary>
public static class Loc
{
    /// <summary>Translates a key and optionally formats placeholders ({0}, {1}, ...).</summary>
    public static string T(string key, params object[] args) =>
        LocalizationManager.Instance.Translate(key, args);
}

using System.Globalization;

namespace DualPad.Core;

/// <summary>
/// D6: user-facing text in Korean or English. Each string is written in both languages where it is used
/// (<c>L.T("한국어", "English")</c>), so the two never drift apart and there is no resource file to keep in sync.
/// Logs, the status JSON and diagnostics stay in English.
/// </summary>
public static class L
{
    /// <summary>True: Korean text; false: English. Set once at startup from <see cref="Config.HostOptions.Language"/>.</summary>
    public static bool Korean { get; private set; } = IsKorean("auto", CultureInfo.CurrentUICulture);

    /// <summary>Picks the language for a setting ("auto", "ko" or "en"); "auto" follows the Windows display language.</summary>
    public static bool IsKorean(string? setting, CultureInfo uiCulture) => setting switch
    {
        "ko" => true,
        "en" => false,
        _ => uiCulture.TwoLetterISOLanguageName == "ko",
    };

    public static void Use(string? setting) => Korean = IsKorean(setting, CultureInfo.CurrentUICulture);

    public static string T(string ko, string en) => Korean ? ko : en;
}

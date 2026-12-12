using System.Globalization;
using Ozzvuchka.Core.Models;

namespace Ozzvuchka.Core.Localization;

/// <summary>The strings the app itself shows, in Russian and English.</summary>
/// <remarks>
/// Kept as plain code rather than resource files so the build has nothing to
/// generate and the two languages cannot drift apart silently: a missing key is
/// a compile-time constant, not a runtime lookup that falls back to English.
/// </remarks>
public static class Strings
{
    private static AppLanguage _language = AppLanguage.Russian;

    public static void SetLanguage(AppLanguage language) => _language = language;

    /// <summary>The language the app is really showing, resolving "как в системе".</summary>
    public static bool IsRussian => _language switch
    {
        AppLanguage.Russian => true,
        AppLanguage.English => false,
        _ => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru",
    };

    /// <summary>Picks the Russian or English text.</summary>
    public static string T(string ru, string en) => IsRussian ? ru : en;
}

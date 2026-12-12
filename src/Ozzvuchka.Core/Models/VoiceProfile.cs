namespace Ozzvuchka.Core.Models;

/// <summary>One way of speaking: an installed voice, plus the pitch it is used at.</summary>
/// <remarks>
/// Windows ships a Russian voice ("Microsoft Irina") always, and a set of
/// English and other voices as language packs are added. Characters beyond what
/// is installed are made by using the same voice at a different pitch, which is
/// why profiles carry a pitch multiplier and why real voices are offered first.
/// </remarks>
public sealed record VoiceProfile(
    string Id,
    string Name,
    string BaseId,
    VoiceGender Gender,
    string Language,
    double Pitch,
    double RateScale)
{
    /// <summary>True when the profile is a pitch-shifted copy rather than a real extra voice.</summary>
    public bool IsSynthetic => Id.Contains("#synth", StringComparison.Ordinal);

    /// <summary>True when the user added this voice by hand on the Voices page.</summary>
    public bool IsCustom => Id.StartsWith("custom#", StringComparison.Ordinal);

    public bool IsMale => Gender == VoiceGender.Male;

    /// <summary>The language name shown next to the voice, e.g. "Английский".</summary>
    public string LanguageLabel => LanguageNames.For(Language);
}

/// <summary>One voice the user added themselves: an installed base plus its own pitch.</summary>
public sealed class CustomVoice
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    /// <summary>The installed voice it is built on.</summary>
    public string BaseId { get; set; } = string.Empty;
    public VoiceGender Gender { get; set; } = VoiceGender.Male;
    /// <summary>0.5...2, where 1 is the voice as installed.</summary>
    public double Pitch { get; set; } = 1.0;
    public double RateScale { get; set; } = 1.0;
    public string Language { get; set; } = "ru-RU";

    public CustomVoice Clone() => (CustomVoice)MemberwiseClone();

    public VoiceProfile ToProfile() =>
        new(Id, Name, BaseId, Gender, Language, Pitch, RateScale);
}

/// <summary>The language names the app shows for a voice, in both languages.</summary>
public static class LanguageNames
{
    public static string For(string language)
    {
        var ru = Ozzvuchka.Core.Localization.Strings.IsRussian;
        var code = language.Split('-')[0].ToLowerInvariant();
        return code switch
        {
            "ru" => ru ? "Русский" : "Russian",
            "en" => ru ? "Английский" : "English",
            "de" => ru ? "Немецкий" : "German",
            "fr" => ru ? "Французский" : "French",
            "es" => ru ? "Испанский" : "Spanish",
            "it" => ru ? "Итальянский" : "Italian",
            "pl" => ru ? "Польский" : "Polish",
            "uk" => ru ? "Украинский" : "Ukrainian",
            "tr" => ru ? "Турецкий" : "Turkish",
            "ja" => ru ? "Японский" : "Japanese",
            "ko" => ru ? "Корейский" : "Korean",
            "zh" => ru ? "Китайский" : "Chinese",
            "pt" => ru ? "Португальский" : "Portuguese",
            "nl" => ru ? "Нидерландский" : "Dutch",
            "cs" => ru ? "Чешский" : "Czech",
            "sv" => ru ? "Шведский" : "Swedish",
            "ar" => ru ? "Арабский" : "Arabic",
            _ => language,
        };
    }
}

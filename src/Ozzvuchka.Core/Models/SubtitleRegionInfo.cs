namespace Ozzvuchka.Core.Models;

/// <summary>A rectangle as a fraction of the picture, origin at the top-left.</summary>
public readonly record struct Fraction(float X, float Y, float Width, float Height);

public static class SubtitleRegionInfo
{
    /// <summary>The band of the picture to read, as fractions of its size.</summary>
    /// <remarks>
    /// The band is given as a fraction of the picture so the same preset works at
    /// 720p, 1080p and 4K alike.
    /// </remarks>
    public static Fraction NormalizedRect(this SubtitleRegion region) => region switch
    {
        SubtitleRegion.Bottom => new Fraction(0.02f, 0.78f, 0.96f, 0.20f),
        SubtitleRegion.BottomTall => new Fraction(0.02f, 0.68f, 0.96f, 0.30f),
        SubtitleRegion.LowerThird => new Fraction(0.02f, 0.62f, 0.96f, 0.30f),
        SubtitleRegion.Center => new Fraction(0.05f, 0.25f, 0.90f, 0.50f),
        SubtitleRegion.WholeScreen => new Fraction(0f, 0f, 1f, 1f),
        _ => new Fraction(0.02f, 0.78f, 0.96f, 0.20f),
    };

    /// <summary>The OCR language tags for a subtitle language, most likely first.</summary>
    public static string[] OcrLanguages(this SubtitleLanguage language) => language switch
    {
        SubtitleLanguage.English => new[] { "en-US" },
        SubtitleLanguage.Russian => new[] { "ru-RU" },
        _ => new[] { "en-US", "ru-RU" },
    };
}

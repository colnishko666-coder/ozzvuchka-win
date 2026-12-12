using Ozzvuchka.Core.Models;

namespace Ozzvuchka.Core.Text;

/// <summary>Cleans up what the recogniser read before anything is done with it.</summary>
public static class LineText
{
    /// <summary>Collapses whitespace and drops the characters the recogniser invents at edges.</summary>
    public static string Normalise(string text)
    {
        var collapsed = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return collapsed.Trim().Trim('|', '-', '\u2013', '\u2014', '_', '\u2022', '\u00B7', '.', ' ');
    }

    /// <summary>True when the line is too short or too empty to be a subtitle.</summary>
    public static bool IsUsable(string text)
    {
        var letters = text.Count(char.IsLetter);
        return letters >= 2;
    }

    /// <summary>True when the text contains any Cyrillic: the line is already Russian.</summary>
    public static bool LooksRussian(string text) =>
        text.Any(c => c is >= '\u0400' and <= '\u04FF');

    /// <summary>True when the text contains Latin letters and no Cyrillic.</summary>
    public static bool LooksLatin(string text) =>
        text.Any(c => c is >= 'A' and <= 'z') && !LooksRussian(text);
}

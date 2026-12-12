using System.Text;

namespace Ozzvuchka.Core.Text;

using Ozzvuchka.Core.Models;

/// <summary>Finds a speaker name at the front of a subtitle line.</summary>
/// <remarks>
/// Games separate the name from the line in a handful of ways — "JOHN:",
/// "JOHN —", "[JOHN]", "JOHN (angry):" — so each form is tried in turn, and the
/// risky ones are accepted only for a name the app actually knows: "Mr. Smith
/// arrived" and "WAIT!" are ordinary lines, not characters.
/// </remarks>
public static class SpeakerParser
{
    /// <summary>A parsed line: a speaker and what they say.</summary>
    public sealed record Parsed(string? Speaker, string? BareName, string Text);

    public static Parsed Parse(string raw)
    {
        var line = raw.Trim();
        if (line.Length == 0) return new Parsed(null, null, raw);

        // Colon forms first: the most reliable
        foreach (var separator in new[] { ':', '\uFF1A' })
        {
            var at = line.IndexOf(separator);
            if (at <= 0) continue;
            var head = line[..at].Trim();
            if (CleanName(head) is not { } name || !LooksLikeName(name)) continue;
            var rest = line[(at + 1)..].Trim();
            return rest.Length == 0 ? new Parsed(null, name, string.Empty) : new Parsed(name, null, rest);
        }

        // "[JOHN] Hello" and "[JOHN]"
        if (line.StartsWith('['))
        {
            var close = line.IndexOf(']');
            if (close > 1)
            {
                var head = line[1..close];
                var rest = line[(close + 1)..].Trim();
                if (CleanName(head) is { } name && LooksLikeName(name))
                {
                    return rest.Length == 0 ? new Parsed(null, name, string.Empty) : new Parsed(name, null, rest);
                }
            }
        }

        // "JOHN — Hello" and "JOHN – Hello"
        foreach (var dash in new[] { '\u2014', '\u2013' })
        {
            var at = line.IndexOf(dash);
            if (at <= 0) continue;
            var head = line[..at].Trim();
            var rest = line[(at + 1)..].Trim();
            if (rest.Length > 0 && CleanName(head) is { } name && LooksLikeName(name))
            {
                return new Parsed(name, null, rest);
            }
        }

        // "JOHN. Hello there" — a full stop right after the first word and the
        // sentence carries on: the name was capitalised as a label. Accepted only
        // for a known name, since a full stop after a short word is easy to get wrong
        var dot = line.IndexOf('.');
        if (dot > 0 && dot <= 20)
        {
            var head = line[..dot];
            var rest = line[(dot + 1)..].Trim();
            var words = head.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (rest.Length > 0 && words.Length <= 2 && char.IsUpper(rest[0])
                && CleanName(head) is { } name && VoiceNames.GenderOfSpeaker(name) is not null)
            {
                return new Parsed(name, null, rest);
            }
        }

        // A whole short line that is only a name, printed above the dialogue.
        // Only for a name the app knows: everyone shouts in games, "WAIT!" is not one
        if (line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= 3
            && CleanName(line) is { } bare && VoiceNames.GenderOfSpeaker(bare) is not null)
        {
            return new Parsed(null, bare, string.Empty);
        }

        return new Parsed(null, null, line);
    }

    /// <summary>Strips punctuation and brackets, and rejects the obvious non-names.</summary>
    private static string? CleanName(string head)
    {
        var name = head.Trim().Trim('"', '\'', '.', ',', '!', '?', ':', ';', '\u2014', '\u2013', '-', '\u2026', '\u00AB', '\u00BB');
        // "JOHN (angry)" and "JOHN, quietly"
        var cut = name.IndexOfAny(new[] { '(', ',' });
        if (cut > 0) name = name[..cut].Trim();
        if (name.Length == 0 || name.Length > 32) return null;
        if (!name.Any(char.IsLetter)) return null;
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length is 0 or > 3) return null;
        // Numbers and times ("12:30", "Chapter 2") are not speakers
        if (name.Any(char.IsDigit)) return null;
        if (StopWords.Contains(name.ToLowerInvariant())) return null;
        // A single lowercase word is far more likely a subtitle artefact than a name
        if (words.Length == 1 && char.IsLower(name[0])) return null;
        // Shouting is everywhere in games; long all-caps strings are not names
        if (words.Length > 2 && !name.Any(char.IsLower) && name.Length > 20) return null;
        return name;
    }

    /// <summary>The name must actually look like one: a known name, or capitalised words.</summary>
    private static bool LooksLikeName(string name)
    {
        if (VoiceNames.GenderOfSpeaker(name) is not null) return true;
        if (name.Length == 0 || char.IsLower(name[0])) return false;
        return name.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(w => !char.IsLower(w[0]));
    }

    /// <summary>Words that look like a label but are part of the line.</summary>
    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        "chapter", "part", "act", "scene", "note", "warning", "hint", "tutorial", "objective",
        "глава", "часть", "акт", "заметка", "внимание", "подсказка", "задание", "цель",
        "new", "новое", "новый", "конец", "начало", "пролог", "эпилог",
    };
}

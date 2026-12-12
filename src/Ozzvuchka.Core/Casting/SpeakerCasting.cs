using Ozzvuchka.Core.Models;
using Ozzvuchka.Core.Text;

namespace Ozzvuchka.Core.Casting;

/// <summary>One line of dialogue, with the speaker taken off the front when there was one.</summary>
public sealed record DubLine(string? Speaker, string Text);

/// <summary>Works out who is talking, and which voice should say it.</summary>
/// <remarks>
/// Subtitles name the speaker in front of the line — "JOHN: Hello.", "МЭРИ — Да.",
/// or on the line above as a bare name. That name, plus how the game has used it
/// before, is enough to give each character a steady voice: the same man always
/// sounds male, and two men in the same scene don't sound alike, because each
/// distinct name is handed one of several voices in turn.
///
/// A character is cast separately per language, so switching between translated
/// and original voices never leaves a man speaking with a woman's voice.
/// </remarks>
public sealed class SpeakerCasting
{
    private DubSettings _settings;
    private readonly List<VoiceProfile> _all;

    /// <summary>The voice each character has been given, keyed by "language|name".</summary>
    private readonly Dictionary<string, string> _assigned = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Characters in the order they first spoke, so the cast is stable across a scene.</summary>
    private readonly List<string> _order = new();

    /// <summary>The name printed on its own line, for games that put it above the dialogue.</summary>
    private string? _pendingSpeaker;
    private long _pendingSpeakerAt;

    public SpeakerCasting(DubSettings settings, List<VoiceProfile> all)
    {
        _settings = settings;
        _all = all;
    }

    public IReadOnlyList<VoiceProfile> Voices => _all;

    /// <summary>The characters that have spoken, and the voice each one uses.</summary>
    public IReadOnlyList<(string Name, VoiceProfile Voice)> CastList
    {
        get
        {
            var list = new List<(string, VoiceProfile)>();
            foreach (var key in _order)
            {
                if (!_assigned.TryGetValue(key, out var id)) continue;
                var profile = Find(id);
                if (profile is null) continue;
                var name = key.Contains('|') ? key[(key.IndexOf('|') + 1)..] : key;
                list.Add((name, profile));
            }
            return list;
        }
    }

    public void Update(DubSettings settings)
    {
        var castChanged = settings.MaleVoiceId != _settings.MaleVoiceId
            || settings.FemaleVoiceId != _settings.FemaleVoiceId
            || settings.MalesPerGender != _settings.MalesPerGender
            || settings.FemalesPerGender != _settings.FemalesPerGender
            || settings.UnknownSpeaker != _settings.UnknownSpeaker;
        _settings = settings;
        if (castChanged) Recast();
    }

    /// <summary>Clears the cast: a new scene, or a new session.</summary>
    public void Reset()
    {
        _assigned.Clear();
        _order.Clear();
        _pendingSpeaker = null;
    }

    /// <summary>Splits a raw recognised line, and picks the voice that should say it.</summary>
    /// <param name="language">The language the line should be spoken in, e.g. "ru".</param>
    public (DubLine Line, VoiceProfile? Profile) Cast(string raw, long nowMs, string language)
    {
        if (!_settings.DetectSpeakers) return (new DubLine(null, raw), NarratorProfile(language));

        var parsed = SpeakerParser.Parse(raw);

        // A line that is only a name ("JOHN") belongs to the line after it
        if (parsed.BareName is { } bare)
        {
            _pendingSpeaker = bare;
            _pendingSpeakerAt = nowMs;
            return (new DubLine(bare, string.Empty), null);
        }

        // A name printed on its own line a moment ago applies to this line
        var speaker = parsed.Speaker;
        if (speaker is null && _pendingSpeaker is { } pending && nowMs - _pendingSpeakerAt < 2500)
        {
            speaker = pending;
        }
        if (parsed.Speaker is not null) _pendingSpeaker = null;

        if (speaker is null || parsed.Text.Length == 0)
        {
            return (new DubLine(null, parsed.Text), NarratorProfile(language));
        }
        return (new DubLine(speaker, parsed.Text), ProfileFor(speaker, language));
    }

    /// <summary>The voice for a character, chosen once and then kept.</summary>
    public VoiceProfile? ProfileFor(string name, string language)
    {
        var key = language.Length > 0 ? language + "|" + name.ToLowerInvariant() : name.ToLowerInvariant();
        if (_assigned.TryGetValue(key, out var id) && Find(id) is { } found) return found;

        var gender = VoiceNames.GenderOfSpeaker(name) ?? _settings.UnknownSpeaker;
        var pool = VoiceCatalog.Pool(_all, _settings, gender, language);
        if (pool.Count == 0) return NarratorProfile(language);

        // Unused voices first, so two characters of the same gender differ while
        // there are voices left; each gender and language keeps its own list
        var used = new HashSet<string>(_assigned.Values, StringComparer.Ordinal);
        var chosen = pool.FirstOrDefault(p => !used.Contains(p.Id)) ?? pool[_order.Count % pool.Count];
        _assigned[key] = chosen.Id;
        _order.Add(key);
        return chosen;
    }

    /// <summary>The voice that speaks a line with no name, and anything unclassified.</summary>
    public VoiceProfile? NarratorProfile(string language)
    {
        if (_all.Count == 0) return null;

        if (_settings.NarratorVoiceId.Length > 0 && Find(_settings.NarratorVoiceId) is { } chosen)
        {
            // The narrator's own pitch is a setting, not a separate profile
            return _settings.NarratorPitch is > 0.01 and not 1.0
                ? chosen with { Id = chosen.Id, Pitch = _settings.NarratorPitch }
                : chosen;
        }

        var candidates = _all.Where(p => VoiceCatalog.LanguageMatches(p.Language, language)).ToList();
        if (candidates.Count == 0) candidates = _all;
        var profile = candidates.FirstOrDefault(p => !p.IsSynthetic) ?? candidates.FirstOrDefault() ?? _all[0];
        return _settings.NarratorPitch is > 0.01 and not 1.0
            ? profile with { Pitch = _settings.NarratorPitch }
            : profile;
    }

    /// <summary>One voice of each gender, for the test buttons on the settings page.</summary>
    public (VoiceProfile? Male, VoiceProfile? Female) SampleVoices(string language)
    {
        var male = VoiceCatalog.Pool(_all, _settings, VoiceGender.Male, language).FirstOrDefault();
        var female = VoiceCatalog.Pool(_all, _settings, VoiceGender.Female, language).FirstOrDefault();
        return (male ?? _all.FirstOrDefault(p => p.Gender == VoiceGender.Male),
                female ?? _all.FirstOrDefault(p => p.Gender == VoiceGender.Female));
    }

    private VoiceProfile? Find(string id) => _all.FirstOrDefault(p => p.Id == id);

    private void Recast()
    {
        var keys = _order.ToList();
        _assigned.Clear();
        _order.Clear();
        foreach (var key in keys)
        {
            var cut = key.IndexOf('|');
            var language = cut > 0 ? key[..cut] : string.Empty;
            var name = cut > 0 ? key[(cut + 1)..] : key;
            _ = ProfileFor(name, language);
        }
    }
}

using Ozzvuchka.Core.Casting;
using Ozzvuchka.Core.Models;
using Ozzvuchka.Core.Text;
using Ozzvuchka.Core.Translate;

namespace Ozzvuchka.Core.Engine;

/// <summary>Something the app shows in its log, with the speaker it belongs to.</summary>
public sealed record SpokenLine(
    string Speaker,
    string Original,
    string Spoken,
    string VoiceName,
    string Language,
    long AtMs);

/// <summary>Speaks a line out loud. The Windows implementation lives in the app.</summary>
public interface ISpeechSink
{
    void Speak(string text, VoiceProfile? profile, string language, DubSettings settings);

    void Stop();

    /// <summary>The line being spoken right now, or null when the voice is quiet.</summary>
    event Action<string?>? SpeakingChanged;

    /// <summary>True while the voice is talking, so the game audio can be ducked.</summary>
    event Action<bool>? BusyChanged;
}

/// <summary>
/// Ties the pieces together: a recognised line goes in, a decision comes out,
/// the speaker is found, the line is translated and the right voice says it.
/// </summary>
/// <remarks>
/// Everything here runs on the UI thread except the translation, which is
/// asynchronous and may answer after the line has already been replaced — hence
/// the generation counter: only the newest line is ever spoken.
/// </remarks>
public sealed class DubEngine
{
    private readonly Func<DubSettings> _settings;
    private List<VoiceProfile> _voices;
    private readonly SpeakerCasting _casting;
    private readonly LineGate _gate;
    private readonly ISpeechSink _sink;
    private ITranslator _translator;

    private int _generation;
    private readonly object _logGate = new();
    private readonly List<SpokenLine> _recent = new();

    public DubEngine(Func<DubSettings> settings, List<VoiceProfile> voices, ISpeechSink sink, ITranslator translator)
    {
        _settings = settings;
        _voices = voices;
        _sink = sink;
        _translator = translator;
        _casting = new SpeakerCasting(settings(), voices);
        _gate = new LineGate(settings);
    }

    /// <summary>The line currently on screen, for the preview in the app.</summary>
    public string Captured => _gate.Captured;

    public string? CurrentSpeaker { get; private set; }

    public IReadOnlyList<SpokenLine> Recent
    {
        get { lock (_logGate) return _recent.ToList(); }
    }

    /// <summary>Raised when a line has been recognised or has gone away.</summary>
    public event Action<string>? CapturedChanged;

    /// <summary>Raised when a line has been spoken, so the app can show who and what.</summary>
    public event Action<SpokenLine>? Spoken;

    /// <summary>The characters heard so far and the voice each one uses.</summary>
    public IReadOnlyList<(string Name, VoiceProfile Voice)> Cast => _casting.CastList;

    public IReadOnlyList<VoiceProfile> Voices => _voices;

    public void SetTranslator(ITranslator translator) => _translator = translator;

    /// <summary>Takes a fresh voice list, e.g. after the user added a voice.</summary>
    public void SetVoices(List<VoiceProfile> voices, DubSettings settings)
    {
        _voices = voices;
        // The casting keeps its own list, so everything starts again from scratch
        _casting.Update(settings);
        _casting.Reset();
    }

    public void UpdateSettings(DubSettings settings)
    {
        _casting.Update(settings);
        if (!settings.Enabled || !settings.ReadSubtitles)
        {
            _sink.Stop();
            _gate.Reset();
            CapturedChanged?.Invoke(string.Empty);
        }
    }

    public void Reset()
    {
        _generation++;
        _casting.Reset();
        _gate.Reset();
        _sink.Stop();
        CurrentSpeaker = null;
        CapturedChanged?.Invoke(string.Empty);
    }

    /// <summary>Speaks arbitrary text, for the "послушать" buttons.</summary>
    public void Preview(string text, VoiceProfile? profile, string language)
    {
        _sink.Speak(text, profile, language, _settings());
    }

    /// <summary>Feeds one read of the screen. Cheap: it never waits on the network.</summary>
    public void OfferLine(string rawLine, int reads, long nowMs)
    {
        var settings = _settings();
        if (!settings.Enabled || !settings.ReadSubtitles) return;

        switch (_gate.Offer(rawLine, reads, nowMs))
        {
            case DubDecision.Cleared:
                CapturedChanged?.Invoke(string.Empty);
                return;
            case DubDecision.Waiting:
                CapturedChanged?.Invoke(_gate.Captured);
                return;
            case DubDecision.Ignore:
                return;
        }

        var line = _gate.Captured;
        CapturedChanged?.Invoke(line);
        _ = SpeakAsync(line, nowMs);
    }

    private async Task SpeakAsync(string line, long nowMs)
    {
        var settings = _settings();
        var generation = ++_generation;

        // Which language this line is in: the original, or Russian after translation
        var originalLanguage = settings.SubtitleLanguage switch
        {
            SubtitleLanguage.Russian => "ru",
            SubtitleLanguage.English => "en",
            _ => LineText.LooksRussian(line) ? "ru" : "en",
        };
        var speakLanguage = settings.OriginalVoices ? originalLanguage : "ru";

        var cast = _casting.Cast(line, nowMs, speakLanguage);
        CurrentSpeaker = cast.Line.Speaker;
        if (cast.Line.Text.Length == 0) return;

        var text = cast.Line.Text;
        // Only an English line needs translating, and only when the voiceover is Russian
        if (!settings.OriginalVoices && settings.TranslateToRussian && LineText.LooksLatin(text))
        {
            try
            {
                text = await _translator.TranslateAsync(text).ConfigureAwait(true);
            }
            catch (Exception)
            {
                // Keep the original: a line read as it is beats silence
            }
            if (generation != _generation) return;
        }

        var entry = new SpokenLine(
            cast.Line.Speaker ?? string.Empty,
            cast.Line.Text,
            text,
            cast.Profile?.Name ?? "—",
            speakLanguage,
            Environment.TickCount64);

        lock (_logGate)
        {
            _recent.Insert(0, entry);
            if (_recent.Count > 40) _recent.RemoveRange(40, _recent.Count - 40);
        }

        Spoken?.Invoke(entry);
        _sink.Speak(text, cast.Profile, speakLanguage, settings);
    }

    public (VoiceProfile? Male, VoiceProfile? Female) SampleVoices(string language) =>
        _casting.SampleVoices(language);

    /// <summary>Which voice would say a given name, for the settings preview.</summary>
    public VoiceProfile? VoiceFor(string name, string language = "ru") => _casting.ProfileFor(name, language);
}

using System.Security;
using Ozzvuchka.Core.Engine;
using Ozzvuchka.Core.Models;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Media.SpeechSynthesis;
using OzzGender = Ozzvuchka.Core.Models.VoiceGender;

namespace Ozzvuchka.App.Services;

/// <summary>Speaks lines with the voices installed on this machine.</summary>
/// <remarks>
/// Windows ships one Russian voice ("Microsoft Irina") and, once language packs
/// are added, voices in other languages too. A single voice is stretched into
/// several characters by shifting its pitch with an SSML tag — that is how a
/// scene with four men sounds like four men without installing anything.
///
/// The line is synthesised to a stream and played by a MediaPlayer: knowing
/// exactly when the voice starts and stops is what the game audio's ducking
/// follows. Speech is serialised, one line at a time, and a new line replaces
/// the one still waiting.
/// </remarks>
public sealed class SpeechService : ISpeechSink
{
    private readonly MediaPlayer _player = new();
    private readonly SemaphoreSlim _one = new(1, 1);
    private CancellationTokenSource? _cts;
    private string? _lastError;

    public event Action<string?>? SpeakingChanged;
    public event Action<bool>? BusyChanged;

    /// <summary>Every voice found on this machine, in every language, with pitch variants.</summary>
    public List<VoiceProfile> Voices { get; private set; } = new();

    /// <summary>The installed voices themselves, before pitch variants, for the "add a voice" dialog.</summary>
    public List<InstalledVoice> Installed { get; private set; } = new();

    /// <summary>Set when the machine has no Russian voice at all.</summary>
    public bool HasRussianVoice => Installed.Any(v => v.Language.StartsWith("ru", StringComparison.OrdinalIgnoreCase));

    public string? LastError => _lastError;

    /// <summary>True while a line is being spoken, for the status line in the app.</summary>
    public bool IsSpeaking { get; private set; }

    /// <summary>True while a line is being spoken, for the status line.</summary>

    public SpeechService()
    {
        _player.Volume = 1.0;
        _player.CommandManager.IsEnabled = false;
    }

    /// <summary>Reads the installed voices and builds the catalog.</summary>
    public void RefreshVoices(IEnumerable<CustomVoice>? custom = null)
    {
        Installed.Clear();
        try
        {
            foreach (var voice in SpeechSynthesizer.AllVoices)
            {
                var name = StripVendor(voice.DisplayName);
                // "Microsoft Irina" — the given name is far more reliable than the
                // gender tag, which the platform gets wrong for several voices
                var gender = VoiceNames.GenderOfVoice(name) ?? FromTag(voice.Gender);
                // The "Natural" voices sound far better and are offered first
                var natural = voice.DisplayName.Contains("Natural", StringComparison.OrdinalIgnoreCase)
                    || voice.DisplayName.Contains("Neural", StringComparison.OrdinalIgnoreCase);
                Installed.Add(new InstalledVoice(voice.Id, name, gender, voice.Language, natural ? 3 : 2));
            }
        }
        catch (Exception ex)
        {
            _lastError = ex.Message;
        }

        var bases = Installed.Select(v => new Ozzvuchka.Core.Casting.VoiceCatalog.BaseVoice(v.Id, v.Name, v.Gender, v.Quality, v.Language));
        Voices = Ozzvuchka.Core.Casting.VoiceCatalog.Build(bases, custom);
    }

    public void Configure(DubSettings settings)
    {
        _player.Volume = Math.Clamp(settings.Volume, 0, 1);
    }

    public void Speak(string text, VoiceProfile? profile, string language, DubSettings settings)
    {
        var line = text.Trim();
        if (line.Length == 0) return;

        _cts?.Cancel();
        var cts = new CancellationTokenSource();
        _cts = cts;

        // Synthesis is slow enough to stall the UI thread, so it runs off it; a
        // newer line cancels this one before it ever reaches the speaker
        _ = Task.Run(() => SpeakAsync(line, profile, language, settings, cts.Token), CancellationToken.None);
    }

    public void Stop()
    {
        _cts?.Cancel();
        _cts = null;
        try
        {
            _player.Pause();
            _player.Source = null;
        }
        catch (Exception)
        {
            // Not playing: nothing to silence
        }
        IsSpeaking = false;
        SpeakingChanged?.Invoke(null);
        BusyChanged?.Invoke(false);
    }

    private async Task SpeakAsync(string line, VoiceProfile? profile, string language, DubSettings settings, CancellationToken ct)
    {
        await _one.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            ct.ThrowIfCancellationRequested();
            await SayAsync(line, profile, language, settings, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // A newer line took over
        }
        catch (Exception ex)
        {
            _lastError = ex.Message;
        }
        finally
        {
            IsSpeaking = false;
            BusyChanged?.Invoke(false);
            SpeakingChanged?.Invoke(null);
            _one.Release();
        }
    }

    private async Task SayAsync(string line, VoiceProfile? profile, string language, DubSettings settings, CancellationToken ct)
    {
        var voice = ResolveVoice(profile, language);
        if (voice is null)
        {
            _lastError = "no-voice";
            return;
        }

        using var synth = new SpeechSynthesizer { Voice = voice };

        // SAPI's rate is ten steps on either side of normal, one step is about 1.1×
        var rate = Math.Clamp(settings.Rate * (profile?.RateScale ?? 1), 0.5, 2.0);
        var steps = (int)Math.Round(Math.Log2(rate) / Math.Log2(1.1));
        synth.Options.SpeakingRate = Math.Clamp(steps, -10, 10);
        synth.Options.AudioVolume = (uint)Math.Clamp(settings.Volume * 100, 0, 100);

        var ssml = BuildSsml(line, profile?.Pitch ?? 1.0, language);
        var stream = await synth.SynthesizeSsmlToStreamAsync(ssml).AsTask(ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();

        IsSpeaking = true;
        SpeakingChanged?.Invoke(line);
        BusyChanged?.Invoke(true);

        _player.Source = MediaSource.CreateFromStream(stream, stream.ContentType);
        var finished = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnEnded(MediaPlayer s, object a) => finished.TrySetResult(true);

        _player.MediaEnded += OnEnded;
        try
        {
            _player.Play();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
            await finished.Task.WaitAsync(linked.Token).ConfigureAwait(false);
        }
        finally
        {
            _player.MediaEnded -= OnEnded;
        }
    }

    /// <summary>The installed voice to use: the profile's own, else one in the line's language.</summary>
    private VoiceInformation? ResolveVoice(VoiceProfile? profile, string language)
    {
        var all = SpeechSynthesizer.AllVoices.ToList();
        if (profile is not null)
        {
            var exact = all.FirstOrDefault(v => v.Id == profile.BaseId);
            if (exact is not null) return exact;
        }

        // No voice in the requested language: a voice in another language reading
        // the line is still understandable, and much better than silence
        var byLanguage = all.Where(v => v.Language.StartsWith(language, StringComparison.OrdinalIgnoreCase)).ToList();
        if (byLanguage.Count > 0) return byLanguage[0];
        return all.FirstOrDefault(v => v.Language.StartsWith("ru", StringComparison.OrdinalIgnoreCase)) ?? all.FirstOrDefault();
    }

    /// <summary>Wraps the line in SSML so its pitch and language can be set.</summary>
    private static string BuildSsml(string text, double pitch, string language)
    {
        var escaped = SecurityElement.Escape(text) ?? text;
        var percent = (int)Math.Round(Math.Clamp((pitch - 1.0) * 100, -60, 60));
        var sign = percent >= 0 ? "+" : string.Empty;
        var tag = language.Split('-')[0].ToLowerInvariant();
        return $"<speak version=\"1.0\" xmlns=\"http://www.w3.org/2001/10/synthesis\" xml:lang=\"{tag}\">"
            + $"<prosody pitch=\"{sign}{percent}%\">{escaped}</prosody></speak>";
    }

    private static string StripVendor(string displayName) =>
        displayName.Replace("Microsoft ", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace(" Desktop", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Trim();

    private static OzzGender FromTag(Windows.Media.SpeechSynthesis.VoiceGender tag) =>
        tag == Windows.Media.SpeechSynthesis.VoiceGender.Male ? OzzGender.Male : OzzGender.Female;
}

/// <summary>One voice as the platform reports it.</summary>
public sealed record InstalledVoice(string Id, string Name, OzzGender Gender, string Language, int Quality);

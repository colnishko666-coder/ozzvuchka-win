using System.Security;
using System.Threading;
using Ozzvuchka.Core.Engine;
using Ozzvuchka.Core.Models;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Media.SpeechSynthesis;
using Windows.Storage.Streams;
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
    private readonly SynchronizationContext? _ui;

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

        // The player is built on the UI thread and has thread affinity: setting
        // Source or calling Play from a pool thread is what made the preview
        // silent. Speaking is therefore marshalled back here.
        _ui = SynchronizationContext.Current;

        // A player failure is silent otherwise: Play() returns, nothing is heard,
        // and the line never ends. Recording it is what makes it diagnosable.
        _player.MediaFailed += (_, args) =>
        {
            _lastError = args.ErrorMessage;
            Log($"MediaFailed: {args.ErrorMessage} ({args.ExtendedErrorCode})");
            Fail?.Invoke(args.ErrorMessage);
        };

        _player.MediaOpened += (_, _) => Log("MediaOpened");
    }

    /// <summary>Raised when a line could not be spoken, with the reason.</summary>
    public event Action<string>? Fail;

    /// <summary>Writes a line to %LOCALAPPDATA%\Ozzvuchka\speech.log.</summary>
    /// <remarks>
    /// Speech failures are invisible from the outside: no exception reaches the
    /// UI, no sound comes out, and the user has nothing to report. This log is
    /// the only trace of what the synthesiser and the player actually did.
    /// </remarks>
    internal static void Log(string message)
    {
        try
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Ozzvuchka");
            Directory.CreateDirectory(dir);
            File.AppendAllText(
                Path.Combine(dir, "speech.log"),
                $"{DateTime.Now:HH:mm:ss.fff} {message}{Environment.NewLine}");
        }
        catch (Exception)
        {
            // Logging must never take the app down
        }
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
            Fail?.Invoke(ex.Message);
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
            Log($"SpeakAsync failed: {ex.GetType().Name}: {ex.Message}");
            Fail?.Invoke(ex.Message);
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
            Log($"no voice for language={language} profile={profile?.Name ?? "null"}");
            Fail?.Invoke("no-voice");
            return;
        }

        Log($"speak voice={voice.DisplayName} lang={voice.Language} text='{line}'");

        // SAPI's rate is ten steps on either side of normal, one step is about 1.1×
        var rate = Math.Clamp(settings.Rate * (profile?.RateScale ?? 1), 0.5, 2.0);
        var steps = (int)Math.Round(Math.Log2(rate) / Math.Log2(1.1));
        var ssml = BuildSsml(line, profile?.Pitch ?? 1.0, language);

        // Everything here runs on a single-threaded apartment. The speech engine
        // synthesises only there: from the thread pool every form answers
        // "parameter is incorrect", which reads like a broken voice but is
        // really only a broken apartment.
        var audio = await RunOnStaAsync<(IRandomAccessStream Audio, string ContentType)>(() =>
        {
            using var synth = new SpeechSynthesizer { Voice = voice };

            // AudioVolume is deliberately left alone. Setting it above 1 makes
            // every following synthesis call fail with "parameter is incorrect",
            // which is why the voice looked broken while the voice list was
            // fine. Loudness is the player's job instead.
            try
            {
                synth.Options.SpeakingRate = Math.Clamp(steps, -10, 10);
                Log($"rate={synth.Options.SpeakingRate}");
            }
            catch (Exception ex)
            {
                Log($"rate rejected ({steps}): {ex.GetType().Name}: {ex.Message}");
            }

            // The cloud voice is the most natural of the lot, so it goes first;
            // then the local neural model, which needs no network; then the
            // built-in voices, which always exist
            var cloud = SynthesiseWithCloudVoice(line, profile, language, settings);
            if (cloud is not null) return cloud.Value;

            var neural = SynthesiseWithNeuralVoice(line, profile, language, settings);
            if (neural is not null)
                return ((IRandomAccessStream)WavToStream(neural), "audio/wav");

            try
            {
                var stream = Synthesise(synth, line, ssml, ct);
                Log($"synthesised {stream.Size} bytes type={stream.ContentType}");
                return ((IRandomAccessStream)stream, stream.ContentType);
            }
            catch (Exception ex)
            {
                Log($"winrt synthesis failed ({ex.GetType().Name}); falling back to sapi");
                var wav = SynthesiseWithSapi(line, profile, language, settings);
                if (wav is null) throw;
                return ((IRandomAccessStream)WavToStream(wav), "audio/wav");
            }
        }, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();

        // Handing the stream to the player and starting it has to happen on the
        // thread the player was created on; from a pool thread the call returns
        // normally and no sound ever comes out
        await RunOnUiAsync(async () =>
        {
            IsSpeaking = true;
            SpeakingChanged?.Invoke(line);
            BusyChanged?.Invoke(true);

            _player.Source = MediaSource.CreateFromStream(audio.Audio, audio.ContentType);
            // Loudness belongs to the player: the synthesiser's own volume knob
            // is the one that breaks synthesis
            _player.Volume = Math.Clamp(settings.Volume, 0.0, 1.0);
            Log("source set, playing");
            var finished = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnEnded(MediaPlayer s, object a) => finished.TrySetResult(true);

            _player.MediaEnded += OnEnded;
            try
            {
                _player.Play();
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
                await finished.Task.WaitAsync(linked.Token).ConfigureAwait(true);
                Log("playback finished");
            }
            finally
            {
                _player.MediaEnded -= OnEnded;
            }
        }).ConfigureAwait(false);
    }

    /// <summary>Turns a line into audio, trying each form the voice may accept.</summary>
    /// <remarks>
    /// The pitch is what makes several characters out of one voice, and it lives
    /// in an SSML tag. Some voice engines reject that tag outright with a bare
    /// "parameter is incorrect" — the OneCore voices on this machine do. A line
    /// spoken flat is still the right words in the right voice, so every form is
    /// tried in turn and the first one that produces audio wins.
    /// </remarks>
    private static SpeechSynthesisStream Synthesise(
        SpeechSynthesizer synth, string line, string ssml, CancellationToken ct)
    {
        var attempts = new (string Name, Func<Task<SpeechSynthesisStream>> Run)[]
        {
            ("ssml", () => synth.SynthesizeSsmlToStreamAsync(ssml).AsTask(ct)),
            // The prosody tag is what several OneCore voices reject; without it
            // the engine still applies the rate and volume set on Options
            ("ssml-plain", () => synth.SynthesizeSsmlToStreamAsync(PlainSsml(line)).AsTask(ct)),
            ("text", () => synth.SynthesizeTextToStreamAsync(line).AsTask(ct)),
            ("text-no-colon", () => synth.SynthesizeTextToStreamAsync(line.Replace(':', ',')).AsTask(ct)),
        };

        Exception? last = null;
        foreach (var attempt in attempts)
        {
            try
            {
                // Blocking is safe here: this thread owns no message pump, so the
                // completion cannot need to marshal back onto it
                var stream = attempt.Run().GetAwaiter().GetResult();
                if (stream.Size > 0)
                {
                    if (attempt.Name != "ssml") Log($"synthesis used {attempt.Name}");
                    return stream;
                }
                Log($"synthesis {attempt.Name} produced an empty stream");
            }
            catch (Exception ex)
            {
                last = ex;
                Log($"synthesis {attempt.Name} failed: {ex.GetType().Name}: {ex.Message}");
            }
        }
        throw last ?? new InvalidOperationException("no synthesis form produced audio");
    }

    /// <summary>Wraps raw WAV bytes as a stream the player can read.</summary>
    private static InMemoryRandomAccessStream WavToStream(byte[] wav)
    {
        var buffer = new InMemoryRandomAccessStream();
        using var writer = new DataWriter(buffer);
        writer.WriteBytes(wav);
        writer.StoreAsync().AsTask().GetAwaiter().GetResult();
        writer.FlushAsync().AsTask().GetAwaiter().GetResult();
        // Disposing the writer closes the stream under it unless it is detached
        // first, which would leave the player a disposed source
        writer.DetachStream();
        buffer.Seek(0);
        return buffer;
    }

    /// <summary>Runs work on a dedicated single-threaded-apartment thread.</summary>
    private static Task<T> RunOnStaAsync<T>(Func<T> work, CancellationToken ct)
    {
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                done.TrySetResult(work());
            }
            catch (Exception ex)
            {
                done.TrySetException(ex);
            }
        })
        {
            IsBackground = true,
            Name = "ozzvuchka-speech",
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return done.Task.WaitAsync(ct);
    }

    /// <summary>Speaks a line with the Microsoft neural voices over the network.</summary>
    /// <remarks>
    /// These are the voices behind Narrator's "natural" set and Edge's read
    /// aloud: full neural models, and by some distance the best Russian here.
    /// They are reached through edge-tts, which mints its own access token, so
    /// no key is needed. Anything that goes wrong — no network, an outage, a
    /// rate limit — returns null and the line falls through to the local
    /// voices rather than going silent.
    /// </remarks>
    private static (IRandomAccessStream Audio, string ContentType)? SynthesiseWithCloudVoice(
        string line, VoiceProfile? profile, string language, DubSettings settings)
    {
        var home = Path.Combine(AppContext.BaseDirectory, "neural");
        var python = Path.Combine(home, "python", "python.exe");
        var script = Path.Combine(home, "cloud.py");
        if (!File.Exists(python) || !File.Exists(script)) return null;
        if (!language.StartsWith("ru", StringComparison.OrdinalIgnoreCase)) return null;

        var voice = profile?.Gender == OzzGender.Male
            ? "ru-RU-DmitryNeural"
            : "ru-RU-SvetlanaNeural";

        var outPath = Path.Combine(Path.GetTempPath(), $"ozzvuchka-cloud-{Guid.NewGuid():N}.mp3");
        try
        {
            var rate = Math.Clamp(settings.Rate * (profile?.RateScale ?? 1), 0.5, 2.0);
            var request = $"{{\"voice\":{Json(voice)},\"text\":{Json(line)},\"out\":{Json(outPath)},\"rate\":{rate.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}}}";

            var (reply, exit) = RunSidecar(python, script, request, 25000);
            if (!File.Exists(outPath))
            {
                Log($"cloud voice gave nothing (exit {exit}): {reply.Trim()}");
                return null;
            }

            var audio = File.ReadAllBytes(outPath);
            if (audio.Length <= 0) return null;
            Log($"cloud voice {voice} produced {audio.Length} bytes");
            return ((IRandomAccessStream)WavToStream(audio), "audio/mpeg");
        }
        catch (Exception ex)
        {
            Log($"cloud voice failed: {ex.GetType().Name}: {ex.Message}");
            return null;
        }
        finally
        {
            try { File.Delete(outPath); } catch (Exception) { }
        }
    }

    /// <summary>Runs a sidecar script with a JSON request and returns its reply.</summary>
    private static (string Reply, int Exit) RunSidecar(string python, string script, string request, int timeoutMs)
    {
        var info = new System.Diagnostics.ProcessStartInfo(python)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        info.ArgumentList.Add(script);

        using var process = System.Diagnostics.Process.Start(info)
            ?? throw new InvalidOperationException("could not start the speech sidecar");

        process.StandardInput.Write(request);
        process.StandardInput.Close();
        var reply = process.StandardOutput.ReadToEnd();
        process.StandardError.ReadToEnd();
        if (!process.WaitForExit(timeoutMs))
        {
            try { process.Kill(true); } catch (Exception) { }
            return ("timed out", -1);
        }
        return (reply, process.ExitCode);
    }

    /// <summary>Speaks a line with the bundled neural voices, if they are installed.</summary>
    /// <remarks>
    /// The voices that ship with Windows are formant synthesisers: clear, but
    /// unmistakably a machine. The neural voices here are small VITS models run
    /// by onnxruntime, and they are what makes a line sound read by a person.
    /// They live beside the app in a self-contained Python runtime, so nothing
    /// has to be installed for them to work, and the app degrades to the
    /// built-in voices when the folder is absent.
    /// </remarks>
    private static byte[]? SynthesiseWithNeuralVoice(
        string line, VoiceProfile? profile, string language, DubSettings settings)
    {
        var home = Path.Combine(AppContext.BaseDirectory, "neural");
        var python = Path.Combine(home, "python", "python.exe");
        var script = Path.Combine(home, "speak.py");
        if (!File.Exists(python) || !File.Exists(script)) return null;

        // Each character keeps its own model, so a scene sounds like a cast
        var voice = NeuralVoiceFor(profile, language, home);
        if (voice is null) return null;

        var outPath = Path.Combine(Path.GetTempPath(), $"ozzvuchka-{Guid.NewGuid():N}.wav");
        try
        {
            // The models are trained near this pace; the app's rate rides on top
            var lengthScale = Math.Clamp(1.0 / Math.Clamp(settings.Rate * (profile?.RateScale ?? 1), 0.5, 2.0), 0.5, 2.0);
            var request = $"{{\"model\":{Json(voice)},\"text\":{Json(line)},\"out\":{Json(outPath)},\"length_scale\":{lengthScale.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}}}";

            var (reply, exit) = RunSidecar(python, script, request, 20000);
            if (!File.Exists(outPath))
            {
                Log($"neural voice produced nothing (exit {exit}): {reply.Trim()}");
                return null;
            }
            var wav = File.ReadAllBytes(outPath);
            Log($"neural voice {Path.GetFileName(voice)} produced {wav.Length} bytes");
            return wav.Length > 44 ? wav : null;
        }
        catch (Exception ex)
        {
            Log($"neural voice failed: {ex.GetType().Name}: {ex.Message}");
            return null;
        }
        finally
        {
            try { File.Delete(outPath); } catch (Exception) { }
        }
    }

    /// <summary>The neural model matching a character, preferring its own gender.</summary>
    private static string? NeuralVoiceFor(VoiceProfile? profile, string language, string home)
    {
        if (!language.StartsWith("ru", StringComparison.OrdinalIgnoreCase)) return null;

        var voices = Path.Combine(home, "voices");
        if (!Directory.Exists(voices)) return null;

        var all = Directory.GetDirectories(voices)
            .Select(d => Path.Combine(d, Path.GetFileName(d) + ".onnx"))
            .Where(File.Exists)
            .ToList();
        if (all.Count == 0) return null;

        // The character's gender decides which models are eligible, so two
        // people in a scene are two different voices rather than one voice at
        // two pitches. The pick is stable per character name, so the same
        // person keeps the same voice from line to line.
        var female = profile?.Gender == OzzGender.Female;
        string[] maleNames = { "denis", "dmitri", "ruslan" };
        var pool = all.Where(v => Path.GetFileName(v).Contains(
                female ? "irina" : maleNames[0], StringComparison.OrdinalIgnoreCase)).ToList();
        if (!female)
        {
            var men = all.Where(v => maleNames.Any(n =>
                Path.GetFileName(v).Contains(n, StringComparison.OrdinalIgnoreCase))).ToList();
            if (men.Count > 0) pool = men;
        }
        if (pool.Count == 0) pool = all;

        var key = profile?.Name ?? string.Empty;
        return pool[StableIndex(key, pool.Count)];
    }

    /// <summary>A name-to-index hash that stays the same across runs.</summary>
    private static int StableIndex(string key, int count)
    {
        if (count <= 1 || key.Length == 0) return 0;
        unchecked
        {
            var hash = 2166136261u;
            foreach (var ch in key)
            {
                hash ^= ch;
                hash *= 16777619u;
            }
            return (int)(hash % (uint)count);
        }
    }

    /// <summary>Quotes a string as a JSON literal.</summary>
    private static string Json(string value) =>
        System.Text.Json.JsonSerializer.Serialize(value);

    /// <summary>Speaks a line through SAPI5 when the WinRT engine refuses.</summary>
    /// <remarks>
    /// Windows has two speech stacks. The WinRT one runs on the OneCore engine,
    /// which on some installs answers every synthesis call with a bare
    /// "parameter is incorrect" no matter the text, the thread or the voice.
    /// SAPI5 is the older stack, keeps its own voice list, and still works —
    /// so it becomes the fallback that keeps the app talking.
    /// </remarks>
    private static byte[]? SynthesiseWithSapi(string line, VoiceProfile? profile, string language, DubSettings settings)
    {
        try
        {
            using var sapi = new System.Speech.Synthesis.SpeechSynthesizer();

            // Prefer the same voice the WinRT path picked, by name
            var wanted = profile?.Name ?? string.Empty;
            var match = sapi.GetInstalledVoices()
                .Select(v => v.VoiceInfo)
                .FirstOrDefault(v => v.Name.Contains(wanted, StringComparison.OrdinalIgnoreCase)
                                     && v.Culture.Name.StartsWith(language, StringComparison.OrdinalIgnoreCase));
            match ??= sapi.GetInstalledVoices()
                .Select(v => v.VoiceInfo)
                .FirstOrDefault(v => v.Culture.Name.StartsWith("ru", StringComparison.OrdinalIgnoreCase));
            if (match is not null) sapi.SelectVoice(match.Name);

            var rate = Math.Clamp(settings.Rate * (profile?.RateScale ?? 1), 0.5, 2.0);
            sapi.Rate = Math.Clamp((int)Math.Round(Math.Log2(rate) / Math.Log2(1.1)), -10, 10);
            sapi.Volume = Math.Clamp((int)Math.Round(settings.Volume * 100), 0, 100);

            using var wav = new MemoryStream();
            sapi.SetOutputToWaveStream(wav);
            sapi.Speak(line);
            sapi.SetOutputToNull();
            var bytes = wav.ToArray();
            Log($"sapi produced {bytes.Length} bytes voice={match?.Name ?? "default"}");
            return bytes.Length > 0 ? bytes : null;
        }
        catch (Exception ex)
        {
            Log($"sapi failed: {ex.GetType().Name}: {ex.Message}");
            return null;
        }
    }

    /// <summary>The smallest SSML that still names the language, with no prosody.</summary>
    private static string PlainSsml(string text)
    {
        var escaped = SecurityElement.Escape(text) ?? text;
        return "<speak version=\"1.0\" xmlns=\"http://www.w3.org/2001/10/synthesis\" xml:lang=\"ru\">"
            + escaped + "</speak>";
    }

    /// <summary>Runs an action on the thread that built the player.</summary>
    private Task RunOnUiAsync(Func<Task> action)
    {
        var ui = _ui;
        if (ui is null || SynchronizationContext.Current == ui) return action();

        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        ui.Post(async _ =>
        {
            try
            {
                await action().ConfigureAwait(true);
                done.TrySetResult(true);
            }
            catch (Exception ex)
            {
                done.TrySetException(ex);
            }
        }, null);
        return done.Task;
    }

    /// <summary>Runs a function on the thread that built the player, keeping its result.</summary>
    private Task<T> RunOnUiAsync<T>(Func<Task<T>> action)
    {
        var ui = _ui;
        if (ui is null || SynchronizationContext.Current == ui) return action();

        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        ui.Post(async _ =>
        {
            try
            {
                done.TrySetResult(await action().ConfigureAwait(true));
            }
            catch (Exception ex)
            {
                done.TrySetException(ex);
            }
        }, null);
        return done.Task;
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

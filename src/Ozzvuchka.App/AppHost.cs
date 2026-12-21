using System.Text.Json;
using Ozzvuchka.Core.Casting;
using Ozzvuchka.Core.Engine;
using Ozzvuchka.Core.Localization;
using Ozzvuchka.Core.Models;
using Ozzvuchka.Core.Translate;
using Ozzvuchka.App.Services;
using Microsoft.UI.Dispatching;

namespace Ozzvuchka.App;

/// <summary>The pieces of the app that live as long as the window does.</summary>
/// <remarks>
/// One instance, created before the window opens: the settings, the voice
/// catalog, the engine, the screen reader and the speech sink all refer to each
/// other, and creating them in one place keeps that wiring out of the pages.
/// </remarks>
public sealed class AppHost
{
    public static AppHost Current { get; } = new();

    private readonly string _settingsPath;

    public DubSettings Settings { get; private set; }
    public List<VoiceProfile> Voices { get; private set; } = new();
    public DubEngine Engine { get; }
    public CaptureCoordinator Capture { get; } = new();
    public SpeechService Speech { get; } = new();
    public AudioDucker Ducker { get; } = new();
    public TranslationCache TranslationCache { get; } = new();
    public DispatcherQueue? Dispatcher { get; set; }

    /// <summary>Raised after the settings changed, so every page can refresh.</summary>
    public event Action? SettingsChanged;

    /// <summary>Raised when a voice was added or removed by the user.</summary>
    public event Action? VoicesChanged;

    private AppHost()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Ozzvuchka");
        Directory.CreateDirectory(dir);
        _settingsPath = Path.Combine(dir, "settings.json");

        Settings = File.Exists(_settingsPath)
            ? DubSettings.FromJson(File.ReadAllText(_settingsPath))
            : new DubSettings();

        Strings.SetLanguage(Settings.Language);

        Speech.RefreshVoices(Settings.CustomVoices);
        Voices = Speech.Voices;

        Speech.Configure(Settings);
        Engine = new DubEngine(() => Settings, Voices, Speech, CreateTranslator());
        Capture.LineRead += OnLineRead;

        // The voice speaks through the same player that ducks the game audio
        Speech.BusyChanged += busy =>
        {
            if (busy && Settings.DuckEnabled) Ducker.Duck((float)(1 - Settings.DuckGameAudio));
            else Ducker.Restore();
        };
    }

    public void Start()
    {
        SpeechService.Log($"app start: enabled={Settings.Enabled} read={Settings.ReadSubtitles} title='{Settings.WindowTitle}'");
        Speech.Configure(Settings);
        Engine.UpdateSettings(Settings);
        // The app was left switched on, so reading starts again on its own
        if (Settings.Enabled && Settings.ReadSubtitles) StartReading();
    }

    /// <summary>Saves the settings and pushes them through everything that uses them.</summary>
    /// <remarks>
    /// Reading is restarted only when something the reader depends on changed —
    /// the window, the area, the language, the sampling rate. Restarting on every
    /// slider move would make the app stutter while the user drags it.
    /// </remarks>
    public void Apply(DubSettings settings, bool save = true)
    {
        var previous = Settings;
        Settings = settings;
        Strings.SetLanguage(settings.Language);
        Speech.Configure(settings);
        Engine.UpdateSettings(settings);
        if (save) Save();

        var readingChanged = previous.WindowHandle != settings.WindowHandle
            || previous.Region != settings.Region
            || previous.SubtitleLanguage != settings.SubtitleLanguage
            || previous.SampleMilliseconds != settings.SampleMilliseconds
            || previous.Backend != settings.Backend
            || previous.Enabled != settings.Enabled;
        if (readingChanged)
        {
            if (settings.Enabled) StartReading();
            else StopReading();
        }

        SettingsChanged?.Invoke();
    }

    /// <summary>Changes one field and applies it, without the caller copying the object.</summary>
    public void ApplyAndSave(Action<DubSettings> change)
    {
        var copy = Settings.Clone();
        change(copy);
        Apply(copy);
    }

    private void Save()
    {
        try
        {
            File.WriteAllText(_settingsPath, Settings.ToJson());
        }
        catch (IOException)
        {
            // A full or read-only profile must not take the app down
        }
    }

    /// <summary>The translator the settings ask for.</summary>
    public ITranslator CreateTranslator()
    {
        if (!Settings.TranslateToRussian || Settings.OriginalVoices) return new NullTranslator();
        if (Settings.TranslatorKey.Trim().Length > 0)
        {
            return new FallbackTranslator(
                new DeepLTranslator(TranslationCache, Settings.TranslatorKey),
                new MyMemoryTranslator(TranslationCache));
        }
        return new MyMemoryTranslator(TranslationCache);
    }

    /// <summary>Rebuilds the voice list: after the system gained a voice, or the user added one.</summary>
    public void RefreshVoices()
    {
        Speech.RefreshVoices(Settings.CustomVoices);
        Voices = Speech.Voices;
        Engine.SetVoices(Voices, Settings);
        Engine.SetTranslator(CreateTranslator());
        VoicesChanged?.Invoke();
    }

    private void OnLineRead(string line, int reads)
    {
        var dispatcher = Dispatcher;
        if (dispatcher is null || dispatcher.HasThreadAccess)
        {
            Engine.OfferLine(line, reads, Environment.TickCount64);
            return;
        }
        dispatcher.TryEnqueue(() => Engine.OfferLine(line, reads, Environment.TickCount64));
    }

    /// <summary>Starts reading the picked window.</summary>
    public void StartReading()
    {
        SpeechService.Log($"start reading requested: enabled={Settings.Enabled} read={Settings.ReadSubtitles} hwnd={Settings.WindowHandle} title='{Settings.WindowTitle}'");
        // A window handle means nothing across restarts, so only the title is
        // saved. After a relaunch the handle is 0 and the window has to be found
        // again, otherwise reading silently does nothing.
        if (Settings.WindowHandle == 0) ReattachWindow();
        if (Settings.WindowHandle == 0) return;

        Capture.Start(
            Settings.WindowHandle,
            Settings.WindowTitle,
            Settings.Region.NormalizedRect(),
            Settings.SubtitleLanguage.OcrLanguages(),
            Settings.SampleMilliseconds,
            Settings.Backend == CaptureBackend.ScreenCopy);
        Ducker.Attach(Settings.WindowHandle);
    }

    /// <summary>Finds the saved window again after the app was restarted.</summary>
    private void ReattachWindow()
    {
        var wanted = Settings.WindowTitle.Trim();
        if (wanted.Length == 0) return;

        var windows = CaptureCoordinator.ListWindows();
        SpeechService.Log($"reattach: looking for '{wanted}' among {windows.Count}: " +
            string.Join("; ", windows.Select(w => $"{w.Title}={w.Handle}")));
        var match = windows.FirstOrDefault(w => string.Equals(w.Title, wanted, StringComparison.Ordinal))
            ?? windows.FirstOrDefault(w => w.Title.Contains(wanted, StringComparison.OrdinalIgnoreCase))
            ?? windows.FirstOrDefault(w => w.LooksLikeRemotePlay);
        if (match is null)
        {
            SpeechService.Log("reattach: no matching window");
            return;
        }

        Settings.WindowHandle = match.Handle;
        Settings.WindowTitle = match.Title;
        Save();
        SpeechService.Log($"reattach: using '{match.Title}' hwnd={match.Handle}");
    }

    public void StopReading()
    {
        Capture.Stop();
        Ducker.Restore();
    }

    /// <summary>Turns the voiceover on or off, starting or stopping the reader with it.</summary>
    public void SetEnabled(bool enabled)
    {
        ApplyAndSave(s =>
        {
            s.Enabled = enabled;
            s.ReadSubtitles = true;
        });
        if (enabled) StartReading();
        else StopReading();
        Engine.Reset();
    }

    /// <summary>Picks a window and starts reading it.</summary>
    public void UseWindow(CaptureCoordinator.WindowInfo window)
    {
        ApplyAndSave(s =>
        {
            s.WindowHandle = window.Handle;
            s.WindowTitle = window.Title;
        });
        Ducker.Attach(window.Handle);
        Engine.Reset();
        if (Settings.Enabled) StartReading();
    }
}

/// <summary>Tries the first translator and falls back to the second.</summary>
public sealed class FallbackTranslator : ITranslator
{
    private readonly ITranslator _first;
    private readonly ITranslator _second;

    public FallbackTranslator(ITranslator first, ITranslator second)
    {
        _first = first;
        _second = second;
    }

    public string Name => _first.Name;

    public async Task<string> TranslateAsync(string text, CancellationToken ct = default)
    {
        var result = await _first.TranslateAsync(text, ct).ConfigureAwait(false);
        if (!string.Equals(result, text, StringComparison.Ordinal)) return result;
        return await _second.TranslateAsync(text, ct).ConfigureAwait(false);
    }
}

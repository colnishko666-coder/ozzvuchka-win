using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ozzvuchka.Core.Models;

/// <summary>Where on the picture the game draws its subtitles.</summary>
public enum SubtitleRegion
{
    /// <summary>Bottom 20% of the picture: the usual subtitle band in games.</summary>
    Bottom,

    /// <summary>Bottom 30%: for games with two-line subtitles and speaker names.</summary>
    BottomTall,

    /// <summary>Bottom third minus the lowest edge, for games that draw their own bar.</summary>
    LowerThird,

    /// <summary>The middle, for games with subtitles above the centre.</summary>
    Center,

    /// <summary>Everywhere: slower, but never misses the text.</summary>
    WholeScreen,
}

/// <summary>Which language the game's subtitles are written in.</summary>
public enum SubtitleLanguage
{
    English,
    Russian,
    Auto,
}

/// <summary>How the Russian line is spoken.</summary>
public enum DubTiming
{
    /// <summary>Start talking as soon as the line has been on screen for a moment.</summary>
    Prompt,

    /// <summary>Wait a little longer, in case the game is still revealing the line.</summary>
    Relaxed,
}

public enum VoiceGender
{
    Male,
    Female,
}

/// <summary>How the app takes the picture.</summary>
public enum CaptureBackend
{
    /// <summary>Windows Graphics Capture: takes a window as the desktop shows it.</summary>
    GraphicsCapture,

    /// <summary>Reads the pixels straight off the screen. The fallback.</summary>
    ScreenCopy,
}

public enum AppLanguage
{
    System,
    Russian,
    English,
}

/// <summary>Everything the dubbing layer remembers between sessions.</summary>
public sealed class DubSettings
{
    /// <summary>The master switch, "озвучка включена".</summary>
    public bool Enabled { get; set; }

    /// <summary>Read the subtitles off the picture and speak them.</summary>
    public bool ReadSubtitles { get; set; } = true;

    public SubtitleRegion Region { get; set; } = SubtitleRegion.Bottom;

    public SubtitleLanguage SubtitleLanguage { get; set; } = SubtitleLanguage.English;

    public DubTiming Timing { get; set; } = DubTiming.Prompt;

    /// <summary>Send an English line through translation before it is spoken.</summary>
    public bool TranslateToRussian { get; set; } = true;

    /// <summary>Voice profile id; empty means "pick automatically".</summary>
    public string NarratorVoiceId { get; set; } = string.Empty;

    public string MaleVoiceId { get; set; } = string.Empty;

    public string FemaleVoiceId { get; set; } = string.Empty;

    /// <summary>Give each character its own voice, taken from the name in the line.</summary>
    public bool DetectSpeakers { get; set; } = true;

    /// <summary>Which voice speaks when no name can be recognised.</summary>
    public VoiceGender UnknownSpeaker { get; set; } = VoiceGender.Female;

    /// <summary>How many distinct voices each gender is spread over.</summary>
    public int MalesPerGender { get; set; } = 3;

    public int FemalesPerGender { get; set; } = 3;

    /// <summary>0...1, the voice over the game audio.</summary>
    public double Volume { get; set; } = 0.9;

    /// <summary>0...1, how far the game audio drops while the voice talks. 0 keeps it as is.</summary>
    public double DuckGameAudio { get; set; } = 0.7;

    /// <summary>0.5...2, speaking rate.</summary>
    public double Rate { get; set; } = 1.05;

    /// <summary>Show the recognised line inside the app, for tuning the region.</summary>
    public bool ShowCapturedText { get; set; } = true;

    /// <summary>Turn the first recognitions into log entries instead of speech.</summary>
    public bool QuietStart { get; set; }

    /// <summary>Sampling and confirmation knobs most people never touch.</summary>
    public int SampleMilliseconds { get; set; } = 250;

    public double SettleSeconds { get; set; } = 0.55;

    public CaptureBackend Backend { get; set; } = CaptureBackend.GraphicsCapture;

    /// <summary>Title of the window being read, for the list on the main page.</summary>
    public string WindowTitle { get; set; } = string.Empty;

    /// <summary>The window itself. Not saved: it changes every time the app starts.</summary>
    [JsonIgnore]
    public nint WindowHandle { get; set; }

    /// <summary>A DeepL key, when the user has one. Empty means MyMemory.</summary>
    public string TranslatorKey { get; set; } = string.Empty;

    /// <summary>Duck the game's own audio while the voice talks.</summary>
    public bool DuckEnabled { get; set; } = true;

    /// <summary>Speak in the original language of each line instead of translating to Russian.</summary>
    public bool OriginalVoices { get; set; }

    /// <summary>Pitch of the narrator's voice; 1 keeps it as installed.</summary>
    public double NarratorPitch { get; set; } = 1.0;

    /// <summary>Voices the user added by hand on the Voices page.</summary>
    public List<CustomVoice> CustomVoices { get; set; } = new();

    public AppLanguage Language { get; set; } = AppLanguage.Russian;

    /// <summary>How many matching reads in a row make a line confirmed before it is spoken.</summary>
    [JsonIgnore]
    public int Confirmations => Timing == DubTiming.Relaxed ? 3 : 2;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        // A file written by an older version, or by hand, may use either case
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public DubSettings Clone()
    {
        var copy = (DubSettings)MemberwiseClone();
        // The list is the only reference field: without a copy, editing one
        // settings object would silently edit the other
        copy.CustomVoices = CustomVoices.Select(v => v.Clone()).ToList();
        return copy;
    }

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    /// <summary>Reads settings written by any earlier version: a missing field takes its default.</summary>
    public static DubSettings FromJson(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<DubSettings>(json, Options) ?? new DubSettings();
        }
        catch (JsonException)
        {
            return new DubSettings();
        }
    }

    public override bool Equals(object? obj) => obj is DubSettings other && ToJson() == other.ToJson();

    public override int GetHashCode() => ToJson().GetHashCode(StringComparison.Ordinal);
}

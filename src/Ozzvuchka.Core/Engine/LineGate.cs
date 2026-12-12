using Ozzvuchka.Core.Models;
using Ozzvuchka.Core.Text;

namespace Ozzvuchka.Core.Engine;

/// <summary>What the engine decided about a recognised line.</summary>
public enum DubDecision
{
    /// <summary>Nothing worth doing yet.</summary>
    Ignore,

    /// <summary>The line is now on screen, but has not settled.</summary>
    Waiting,

    /// <summary>The line is confirmed and should be spoken.</summary>
    Speak,

    /// <summary>The subtitle went away; the next appearance is a new line.</summary>
    Cleared,
}

/// <summary>Decides when a recognised subtitle line is worth speaking.</summary>
/// <remarks>
/// OCR runs several times a second and reads the same line again and again, so
/// the raw stream is noisy: a line appears, gains a word, gains another, then
/// vanishes. Speaking every read would stutter; waiting for the line to vanish
/// would be far too late.
///
/// The rule: a line has to be read the same way a few times in a row, and has to
/// have stayed unchanged for a moment, before it is spoken once. Anything close
/// to the line just spoken is dropped, which absorbs OCR noise and the frame
/// where one line is being replaced by the next.
/// </remarks>
public sealed class LineGate
{
    private readonly Func<DubSettings> _settings;

    private string _stableLine = string.Empty;
    private long _stableSinceMs;
    private string _lastSpoken = string.Empty;
    private long _lastSpokenAtMs;
    private string _captured = string.Empty;

    public LineGate(Func<DubSettings> settings) => _settings = settings;

    /// <summary>The line currently believed to be on screen.</summary>
    public string Captured => _captured;

    public void Reset()
    {
        _stableLine = string.Empty;
        _captured = string.Empty;
        _lastSpoken = string.Empty;
        _stableSinceMs = 0;
        _lastSpokenAtMs = 0;
    }

    /// <summary>Feeds one read of the screen: the line, and how many reads in a row matched it.</summary>
    public DubDecision Offer(string rawLine, int reads, long nowMs)
    {
        var settings = _settings();
        var line = LineText.Normalise(rawLine);

        // Nothing on screen. The next line that appears is new even if its words
        // match the one just spoken, which is how repeated dialogue works.
        if (line.Length == 0 || !LineText.IsUsable(line))
        {
            var wasShowing = _captured.Length > 0;
            _captured = string.Empty;
            _stableLine = string.Empty;
            _lastSpoken = string.Empty;
            return wasShowing ? DubDecision.Cleared : DubDecision.Ignore;
        }

        _captured = line;

        if (line != _stableLine)
        {
            _stableLine = line;
            _stableSinceMs = nowMs;
            return DubDecision.Waiting;
        }

        // The same line has to settle before it is spoken, so a line the game is
        // still writing is not read out half-finished
        if (reads < settings.Confirmations || nowMs - _stableSinceMs < settings.SettleSeconds * 1000)
        {
            return DubDecision.Waiting;
        }

        if (IsRepeat(_lastSpoken, line)) return DubDecision.Ignore;
        // Two reads of the same line a moment apart are the same subtitle
        if (nowMs - _lastSpokenAtMs < 250 && IsRepeat(_lastSpoken, line)) return DubDecision.Ignore;

        _lastSpoken = line;
        _lastSpokenAtMs = nowMs;
        return DubDecision.Speak;
    }

    /// <summary>True when `line` says the same thing as `previous`.</summary>
    /// <remarks>
    /// Equal, or one is a prefix of the other, which is how a line grows word by
    /// word; long lines the recogniser shuffles slightly are still the same one.
    /// </remarks>
    public static bool IsRepeat(string previous, string line)
    {
        if (previous.Length == 0) return false;
        if (string.Equals(previous, line, StringComparison.Ordinal)) return true;
        var a = previous.ToLowerInvariant();
        var b = line.ToLowerInvariant();
        if (a.StartsWith(b, StringComparison.Ordinal) || b.StartsWith(a, StringComparison.Ordinal)) return true;
        var common = 0;
        var max = Math.Min(a.Length, b.Length);
        while (common < max && a[common] == b[common]) common++;
        return common >= Math.Max(12, max * 3 / 4);
    }
}

using Ozzvuchka.Core.Casting;
using Ozzvuchka.Core.Engine;
using Ozzvuchka.Core.Models;
using Ozzvuchka.Core.Text;

namespace Ozzvuchka.Tests;

/// <summary>Checks the parts of the app that decide what is said and by whom.</summary>
/// <remarks>
/// A plain console runner rather than a test framework: the logic under test has
/// no dependencies, and this way the check runs on any machine with the .NET SDK
/// and nothing else to restore.
/// </remarks>
public static class Program
{
    private static int _failures;
    private static int _checks;

    public static int Main()
    {
        NamesAreRead();
        RiskyLinesAreNotNames();
        CastingGivesEachCharacterItsOwnVoice();
        SameNameKeepsItsVoice();
        OriginalVoicesCastByLanguage();
        TheGateSpeaksOnce();
        TheGateWaitsForSettledLine();
        TheGateForgetsWhenTheLineGoes();
        SettingsSurviveARoundTrip();
        CustomVoicesReachTheCatalog();

        Console.WriteLine($"{_checks} checks, {_failures} failures");
        return _failures == 0 ? 0 : 1;
    }

    // MARK: - Parsing

    private static void NamesAreRead()
    {
        Check("colon", SpeakerParser.Parse("JOHN: Hello there."), "JOHN", "Hello there.");
        Check("colon no space", SpeakerParser.Parse("JOHN:Hello."), "JOHN", "Hello.");
        Check("dash", SpeakerParser.Parse("MARY — I know."), "MARY", "I know.");
        Check("brackets", SpeakerParser.Parse("[JOHN] Run!"), "JOHN", "Run!");
        Check("cyrillic colon", SpeakerParser.Parse("МЭРИ: Привет."), "МЭРИ", "Привет.");
        Check("two-word name", SpeakerParser.Parse("DOCTOR SMITH: Sit down."), "DOCTOR SMITH", "Sit down.");

        // A bare name on its own line belongs to the next one
        var bare = SpeakerParser.Parse("JOHN");
        CheckTrue("bare name", bare.BareName == "JOHN" && bare.Text.Length == 0);
    }

    private static void RiskyLinesAreNotNames()
    {
        // A full stop after a short word is easy to get wrong: only a known name
        // may be taken as a label
        var mr = SpeakerParser.Parse("Mr. Smith arrived yesterday.");
        CheckTrue("Mr. is not a name", mr.Speaker is null && mr.Text.StartsWith("Mr."));

        var wait = SpeakerParser.Parse("WAIT!");
        CheckTrue("shouting is not a name", wait.BareName is null && wait.Speaker is null);

        var time = SpeakerParser.Parse("12:30");
        CheckTrue("a time is not a name", time.Speaker is null);

        var chapter = SpeakerParser.Parse("Chapter 2: The Escape");
        CheckTrue("a chapter label is not a name", chapter.Speaker is null);

        // But a known name with a full stop still works
        var sarah = SpeakerParser.Parse("SARAH. I'm here.");
        CheckTrue("known name with a stop", sarah.Speaker == "SARAH");
    }

    // MARK: - Casting

    private static void CastingGivesEachCharacterItsOwnVoice()
    {
        var settings = new DubSettings();
        var voices = TestVoices();
        var casting = new SpeakerCasting(settings, voices);

        var john = casting.Cast("JOHN: One.", 0, "ru").Profile;
        var mary = casting.Cast("MARY: Two.", 10, "ru").Profile;
        var arthur = casting.Cast("ARTHUR: Three.", 20, "ru").Profile;

        CheckTrue("John is male", john is not null && john.Gender == VoiceGender.Male);
        CheckTrue("Mary is female", mary is not null && mary.Gender == VoiceGender.Female);
        CheckTrue("Arthur is male", arthur is not null && arthur.Gender == VoiceGender.Male);
        CheckTrue("two men differ", john!.Id != arthur!.Id);
    }

    private static void SameNameKeepsItsVoice()
    {
        var settings = new DubSettings();
        var casting = new SpeakerCasting(settings, TestVoices());

        var first = casting.Cast("JOHN: One.", 0, "ru").Profile;
        casting.Cast("MARY: Two.", 10, "ru");
        var again = casting.Cast("JOHN: Three.", 20, "ru").Profile;
        CheckTrue("same man, same voice", first?.Id == again?.Id);
    }

    private static void OriginalVoicesCastByLanguage()
    {
        // In the original-voices mode an English line must get an English voice,
        // not a Russian one reading English
        var settings = new DubSettings { OriginalVoices = true };
        var casting = new SpeakerCasting(settings, TestVoices());

        var english = casting.Cast("JOHN: Hello.", 0, "en").Profile;
        var russian = casting.Cast("ИВАН: Привет.", 10, "ru").Profile;

        CheckTrue("English line, English voice", english?.Language.StartsWith("en") == true);
        CheckTrue("Russian line, Russian voice", russian?.Language.StartsWith("ru") == true);
    }

    // MARK: - The gate

    private static void TheGateSpeaksOnce()
    {
        var settings = new DubSettings();
        var gate = new LineGate(() => settings);
        long now = 0;

        var first = gate.Offer("JOHN: Hello.", 1, now);
        CheckTrue("first read waits", first == DubDecision.Waiting);

        now += 600;
        var second = gate.Offer("JOHN: Hello.", 2, now);
        CheckTrue("settled line is spoken", second == DubDecision.Speak);

        now += 250;
        var third = gate.Offer("JOHN: Hello.", 4, now);
        CheckTrue("the same line is not repeated", third == DubDecision.Ignore);
    }

    private static void TheGateWaitsForSettledLine()
    {
        var settings = new DubSettings { Timing = DubTiming.Relaxed, SettleSeconds = 0.8 };
        var gate = new LineGate(() => settings);

        CheckTrue("growing line waits", gate.Offer("JOHN: I", 1, 0) == DubDecision.Waiting);
        CheckTrue("still growing", gate.Offer("JOHN: I was", 1, 100) == DubDecision.Waiting);
        CheckTrue("not settled yet", gate.Offer("JOHN: I was here", 2, 200) == DubDecision.Waiting);
        CheckTrue("settled and confirmed", gate.Offer("JOHN: I was here", 3, 1000) == DubDecision.Speak);
    }

    private static void TheGateForgetsWhenTheLineGoes()
    {
        var settings = new DubSettings();
        var gate = new LineGate(() => settings);
        gate.Offer("JOHN: Hello.", 1, 0);
        gate.Offer("JOHN: Hello.", 2, 700);
        CheckTrue("cleared when empty", gate.Offer("", 0, 900) == DubDecision.Cleared);

        // The same words showing again later are a new line and are said again
        gate.Offer("JOHN: Hello.", 1, 1000);
        CheckTrue("said again", gate.Offer("JOHN: Hello.", 2, 1700) == DubDecision.Speak);
    }

    // MARK: - Settings

    private static void SettingsSurviveARoundTrip()
    {
        var settings = new DubSettings
        {
            Enabled = true,
            OriginalVoices = true,
            TranslateToRussian = false,
            Region = SubtitleRegion.Center,
            Language = AppLanguage.English,
            MalesPerGender = 4,
        };
        var back = DubSettings.FromJson(settings.ToJson());
        CheckTrue("round trip", back.Enabled && back.OriginalVoices && !back.TranslateToRussian
            && back.Region == SubtitleRegion.Center && back.Language == AppLanguage.English
            && back.MalesPerGender == 4);

        // A file written by an older version has none of the new fields
        var old = DubSettings.FromJson("{\"enabled\":true}");
        CheckTrue("old file loads", old.Enabled && old.FemalesPerGender == 3 && old.CustomVoices.Count == 0);
    }

    private static void CustomVoicesReachTheCatalog()
    {
        var custom = new CustomVoice
        {
            Id = "custom#1",
            Name = "Бархат",
            BaseId = "base-ru",
            Gender = VoiceGender.Male,
            Pitch = 0.8,
            RateScale = 1.0,
            Language = "ru-RU",
        };
        var all = VoiceCatalog.Build(
            new[] { new VoiceCatalog.BaseVoice("base-ru", "Irina", VoiceGender.Female, 2, "ru-RU") },
            new[] { custom });

        var found = all.FirstOrDefault(v => v.Id == "custom#1");
        CheckTrue("custom voice is listed", found is not null && found.Name == "Бархат");
        CheckTrue("custom voice is male", found?.Gender == VoiceGender.Male);
        CheckTrue("custom voice keeps its pitch", Math.Abs((found?.Pitch ?? 0) - 0.8) < 0.001);

        // A Russian line must be able to reach it
        var settings = new DubSettings();
        var pool = VoiceCatalog.Pool(all, settings, VoiceGender.Male, "ru");
        CheckTrue("custom voice is offered for Russian", pool.Any(p => p.Id == "custom#1"));
    }

    // MARK: - Helpers

    private static List<VoiceProfile> TestVoices() => VoiceCatalog.Build(new[]
    {
        new VoiceCatalog.BaseVoice("ru-f", "Irina", VoiceGender.Female, 2, "ru-RU"),
        new VoiceCatalog.BaseVoice("ru-m", "Pavel", VoiceGender.Male, 2, "ru-RU"),
        new VoiceCatalog.BaseVoice("en-m", "David", VoiceGender.Male, 2, "en-US"),
        new VoiceCatalog.BaseVoice("en-f", "Zira", VoiceGender.Female, 2, "en-US"),
    });

    private static void Check(string name, SpeakerParser.Parsed parsed, string speaker, string text)
    {
        _checks++;
        if (parsed.Speaker == speaker && parsed.Text == text) return;
        _failures++;
        Console.WriteLine($"FAIL {name}: got speaker='{parsed.Speaker}' text='{parsed.Text}'");
    }

    private static void CheckTrue(string name, bool ok)
    {
        _checks++;
        if (ok) return;
        _failures++;
        Console.WriteLine($"FAIL {name}");
    }
}

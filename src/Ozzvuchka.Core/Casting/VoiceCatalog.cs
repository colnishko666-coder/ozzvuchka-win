using Ozzvuchka.Core.Models;

namespace Ozzvuchka.Core.Casting;

/// <summary>Builds the voices the machine actually offers, by gender and language.</summary>
public static class VoiceCatalog
{
    /// <summary>A voice as the system reports it, before its pitch variants are made.</summary>
    public sealed record BaseVoice(string Id, string Name, Models.VoiceGender? Gender, int Quality, string Language);

    /// <summary>Pitch used to turn one installed voice into the other gender.</summary>
    private const double MaleFromAny = 0.72, DeepMaleFromAny = 0.62;
    private const double FemaleFromAny = 1.34, HighFemaleFromAny = 1.50;

    /// <summary>Builds the catalog: every real voice, its pitch variants, then the user's own.</summary>
    public static List<VoiceProfile> Build(IEnumerable<BaseVoice> bases, IEnumerable<Models.CustomVoice>? custom = null)
    {
        var list = bases.ToList();
        var male = new List<VoiceProfile>();
        var female = new List<VoiceProfile>();

        foreach (var b in list)
        {
            // A voice whose gender is unknown is treated as female: the unisex
            // names Windows ships are female by a wide margin
            var gender = b.Gender ?? Models.VoiceGender.Female;
            var variants = gender == Models.VoiceGender.Male
                ? new[] { (1.0, string.Empty), (0.84, "ниже"), (1.16, "выше") }
                : new[] { (1.0, string.Empty), (0.88, "ниже"), (1.14, "выше") };

            foreach (var (pitch, suffix) in variants)
            {
                var profile = new VoiceProfile(
                    $"{b.Id}#{pitch:0.00}",
                    suffix.Length == 0 ? b.Name : $"{b.Name} — {suffix}",
                    b.Id,
                    gender,
                    b.Language,
                    pitch,
                    1.0);
                (gender == Models.VoiceGender.Male ? male : female).Add(profile);
            }
        }

        // Nobody installed a voice of that gender: make one from what is here so
        // the pickers still have something. It sounds shifted, not real.
        if (male.Count == 0 && list.Count > 0)
        {
            var b = list[0];
            male.Add(new VoiceProfile($"{b.Id}#synth-{MaleFromAny:0.00}", $"{b.Name} — мужской",
                b.Id, Models.VoiceGender.Male, b.Language, MaleFromAny, 0.97));
            male.Add(new VoiceProfile($"{b.Id}#synth-{DeepMaleFromAny:0.00}", $"{b.Name} — низкий мужской",
                b.Id, Models.VoiceGender.Male, b.Language, DeepMaleFromAny, 0.95));
        }

        if (female.Count == 0 && list.Count > 0)
        {
            var b = list[0];
            female.Add(new VoiceProfile($"{b.Id}#synth-{FemaleFromAny:0.00}", $"{b.Name} — женский",
                b.Id, Models.VoiceGender.Female, b.Language, FemaleFromAny, 1.0));
            female.Add(new VoiceProfile($"{b.Id}#synth-{HighFemaleFromAny:0.00}", $"{b.Name} — высокий женский",
                b.Id, Models.VoiceGender.Female, b.Language, HighFemaleFromAny, 1.02));
        }

        // Real voices before the shifted ones, the better sounding ones first
        male.Sort(Compare);
        female.Sort(Compare);

        var all = new List<VoiceProfile>(male.Count + female.Count);
        all.AddRange(male);
        all.AddRange(female);

        // The voices the user added themselves go last: they are deliberate, but
        // depend on a base voice that may have been removed since
        if (custom is not null)
        {
            var known = new HashSet<string>(list.Select(b => b.Id), StringComparer.Ordinal);
            foreach (var c in custom)
            {
                if (c.Name.Length == 0) continue;
                all.Add(c.ToProfile());
                _ = known;
            }
        }
        return all;

        static int Compare(VoiceProfile a, VoiceProfile b) =>
            Rank(b).CompareTo(Rank(a));

        static int Rank(VoiceProfile p) => p.IsSynthetic ? 0 : (p.IsCustom ? 1 : 2);
    }

    public static List<VoiceProfile> Of(List<VoiceProfile> all, Models.VoiceGender gender) =>
        all.Where(p => p.Gender == gender).ToList();

    /// <summary>The languages the machine has a voice for, Russian first.</summary>
    public static List<string> Languages(List<VoiceProfile> all) =>
        all.Select(p => p.Language)
            .Where(l => l.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(l => l.StartsWith("ru", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ToList();

    /// <summary>The voices a character may get: this gender, in this language.</summary>
    /// <remarks>
    /// When the machine has no voice in the line's own language, a voice in any
    /// language is better than silence — a Russian voice reading English is still
    /// understandable, which is why the app prefers it to giving up.
    /// </remarks>
    public static List<VoiceProfile> Pool(
        List<VoiceProfile> all, Models.DubSettings settings, Models.VoiceGender gender, string language)
    {
        var ofGender = Of(all, gender);
        if (ofGender.Count == 0) return ofGender;

        var sameLanguage = ofGender
            .Where(p => LanguageMatches(p.Language, language))
            .ToList();
        if (sameLanguage.Count == 0) sameLanguage = ofGender;

        var size = Math.Max(1, gender == Models.VoiceGender.Male ? settings.MalesPerGender : settings.FemalesPerGender);
        var chosenId = gender == Models.VoiceGender.Male ? settings.MaleVoiceId : settings.FemaleVoiceId;
        if (chosenId.Length == 0) return sameLanguage.Take(size).ToList();

        // The chosen voice leads, the others of its gender follow, so a scene can
        // still have several men without them all sounding alike
        var lead = sameLanguage.FirstOrDefault(p => p.Id == chosenId);
        var rest = sameLanguage.Where(p => p.Id != chosenId).ToList();
        var pool = new List<VoiceProfile>();
        if (lead is not null) pool.Add(lead);
        pool.AddRange(rest.Take(Math.Max(0, size - (lead is not null ? 1 : 0))));
        return pool.Count > 0 ? pool : sameLanguage.Take(size).ToList();
    }

    /// <summary>True when a voice's language tag serves a line in `language`.</summary>
    public static bool LanguageMatches(string voiceLanguage, string language)
    {
        if (language.Length == 0) return true;
        var a = voiceLanguage.Split('-')[0].ToLowerInvariant();
        var b = language.Split('-')[0].ToLowerInvariant();
        return a == b;
    }
}

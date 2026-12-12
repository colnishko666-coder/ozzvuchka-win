using System.Globalization;
using System.Text;

namespace Ozzvuchka.Core.Models;

/// <summary>Guesses the gender of a voice name or a character name.</summary>
public static class VoiceNames
{
    /// <summary>The gender a voice name gives away, e.g. "Microsoft Irina" → female.</summary>
    public static VoiceGender? GenderOfVoice(string name)
    {
        var key = Normalise(name);
        if (MaleNames.Contains(key)) return VoiceGender.Male;
        if (FemaleNames.Contains(key)) return VoiceGender.Female;
        foreach (var word in key.Split(WordSeparators, StringSplitOptions.RemoveEmptyEntries))
        {
            if (MaleNames.Contains(word)) return VoiceGender.Male;
            if (FemaleNames.Contains(word)) return VoiceGender.Female;
        }
        return null;
    }

    /// <summary>The gender of a character name from a subtitle line, when it can be told.</summary>
    public static VoiceGender? GenderOfSpeaker(string name)
    {
        var key = Normalise(name);
        if (key.Length < 2) return null;
        if (MaleNames.Contains(key)) return VoiceGender.Male;
        if (FemaleNames.Contains(key)) return VoiceGender.Female;

        // "Джон Смит": try each word, since the given name usually comes first
        var words = key.Split(WordSeparators, StringSplitOptions.RemoveEmptyEntries);
        foreach (var word in words)
        {
            if (MaleNames.Contains(word)) return VoiceGender.Male;
            if (FemaleNames.Contains(word)) return VoiceGender.Female;
        }
        foreach (var word in words)
        {
            if (GuessByEnding(word) is { } guess) return guess;
        }
        return null;
    }

    /// <summary>Russian names give themselves away by their ending; English ones mostly don't.</summary>
    private static VoiceGender? GuessByEnding(string word)
    {
        if (word.Length < 3) return null;
        var cyrillic = word.All(c => c is >= '\u0400' and <= '\u04FF');
        if (!cyrillic) return null;

        if (EndsWith(word, "ова", "ева", "ёва", "ина", "ына", "ская", "цкая", "ая", "яя")) return VoiceGender.Female;
        if (EndsWith(word, "ов", "ев", "ёв", "ин", "ын", "ский", "цкий", "ой", "ый", "ий")) return VoiceGender.Male;
        if (EndsWith(word, "а", "я", "ия", "ья")) return VoiceGender.Female;
        // A consonant ending in Russian is a male given name far more often than not
        var last = word[^1];
        if (!"аеёиоуыэюяь".Contains(last)) return VoiceGender.Male;
        return null;
    }

    private static bool EndsWith(string word, params string[] endings) =>
        endings.Any(e => word.EndsWith(e, StringComparison.Ordinal));

    private static string Normalise(string text) =>
        text.Trim().Trim('"', '\'', '.', ',', '!', '?', ':', ';', '—', '–', '-', '(', ')', '[', ']')
            .ToLower(CultureInfo.InvariantCulture)
            .Replace('ё', 'е')
            .Normalize(NormalizationForm.FormC);

    private static readonly char[] WordSeparators = { ' ', '-', '&', '.', '_', '/', '\\', '(', ')', ',' };

    private static readonly HashSet<string> MaleNames = new(StringComparer.Ordinal)
    {
        // English
        "james", "john", "robert", "michael", "william", "david", "richard", "joseph", "thomas",
        "charles", "christopher", "daniel", "matthew", "anthony", "mark", "donald", "steven",
        "paul", "andrew", "joshua", "kenneth", "kevin", "brian", "george", "timothy", "ronald",
        "edward", "jason", "jeffrey", "ryan", "jacob", "gary", "nicholas", "eric", "jonathan",
        "stephen", "larry", "justin", "scott", "brandon", "benjamin", "samuel", "gregory",
        "alexander", "frank", "patrick", "raymond", "jack", "dennis", "jerry", "tyler", "aaron",
        "adam", "henry", "nathan", "douglas", "zachary", "peter", "kyle", "walter", "ethan",
        "jeremy", "harold", "keith", "christian", "roger", "noah", "gerald", "carl", "terry",
        "sean", "austin", "arthur", "lawrence", "jesse", "dylan", "bryan", "joe", "jordan",
        "billy", "bruce", "albert", "willie", "gabriel", "logan", "alan", "juan", "wayne",
        "roy", "ralph", "randy", "eugene", "vincent", "russell", "elijah", "louis", "bobby",
        "philip", "johnny", "bradley", "mason", "lucas", "marcus", "tom", "bob", "bill", "rick",
        "nick", "dan", "sam", "ben", "alex", "mike", "steve", "jake", "chris", "matt", "tim",
        "ted", "tommy", "danny", "jimmy", "eddie", "charlie", "fred", "harry", "oliver",
        "liam", "aiden", "owen", "caleb", "isaac", "connor", "hunter", "eli", "max", "leo",
        "oscar", "victor", "hugo", "felix", "miles", "wesley", "cole", "wyatt", "grant", "dean",
        "kurt", "nathaniel", "seth", "trevor", "clive", "drake", "joel", "barry", "marshall",
        "craig", "neil", "clark", "jared", "elias", "malcolm", "sullivan", "lars", "erik",
        // Russian and Slavic, Latin transliteration
        "dmitri", "dmitry", "ivan", "sergei", "sergey", "nikolai", "nikolay", "oleg", "andrei",
        "andrey", "alexei", "alexey", "maxim", "maksim", "pavel", "boris", "vladimir", "yuri",
        "yury", "viktor", "roman", "artem", "artemiy", "timur", "denis", "konstantin", "igor",
        "lev", "gleb", "matvei", "matvey", "yaroslav", "filipp", "arkady", "stepan", "anton",
        "grigory", "semyon", "semen", "vasily", "taras", "vitaly", "vadim", "kirill", "ilya",
        "ilia", "petr", "rodion", "savva", "yakov", "egor", "zakhar", "bogdan", "vsevolod",
        "vyacheslav", "gennady", "georgy", "german", "daniil", "evgeny", "platon", "rostislav",
        "ruslan", "saveily", "stanislav", "timofey", "fedor", "eduard", "valery", "valentin",
        "vladislav", "arseny", "arkadiy", "mikhail", "nikita", "vanya", "oleksandr", "tarik",
        // Russian, Cyrillic
        "александр", "алексей", "андрей", "антон", "аркадий", "арсений", "артем", "артём",
        "богдан", "борис", "вадим", "валентин", "валерий", "василий", "виктор", "виталий",
        "владимир", "владислав", "всеволод", "вячеслав", "геннадий", "георгий", "герман",
        "глеб", "григорий", "даниил", "денис", "дмитрий", "евгений", "егор", "захар", "иван",
        "игорь", "илья", "кирилл", "константин", "лев", "леонид", "максим", "марк", "матвей",
        "михаил", "никита", "николай", "олег", "павел", "петр", "пётр", "платон", "роман",
        "ростислав", "руслан", "савелий", "семен", "семён", "сергей", "станислав", "степан",
        "тимофей", "тимур", "федор", "фёдор", "филипп", "эдуард", "юрий", "яков", "ярослав",
        "джон", "джек", "майк", "стив", "том", "боб", "билл", "рик", "ник", "дэн", "сэм",
        "бен", "алекс", "ван", "хантер", "логан", "майкл", "роберт", "дэвид", "джеймс",
        "уильям", "ричард", "джозеф", "томас", "чарльз", "генри", "гарри", "оливер",
        "кларк", "джоэл", "коул", "майлз", "сет", "клинт", "барри", "крэйг",
    };

    private static readonly HashSet<string> FemaleNames = new(StringComparer.Ordinal)
    {
        // English
        "mary", "patricia", "jennifer", "linda", "elizabeth", "barbara", "susan", "jessica",
        "sarah", "karen", "nancy", "lisa", "betty", "margaret", "sandra", "ashley", "kimberly",
        "emily", "donna", "michelle", "carol", "amanda", "dorothy", "melissa", "deborah",
        "stephanie", "rebecca", "sharon", "laura", "cynthia", "kathleen", "amy", "angela",
        "shirley", "anna", "brenda", "pamela", "emma", "nicole", "helen", "samantha",
        "katherine", "christine", "debra", "rachel", "carolyn", "janet", "catherine", "maria",
        "heather", "diane", "ruth", "julie", "olivia", "joyce", "virginia", "victoria", "kelly",
        "lauren", "christina", "joan", "evelyn", "judith", "megan", "andrea", "cheryl",
        "hannah", "jacqueline", "martha", "gloria", "teresa", "ann", "sara", "madison",
        "frances", "kathryn", "janice", "jean", "abigail", "alice", "julia", "judy", "sophia",
        "grace", "denise", "amber", "doris", "marilyn", "danielle", "beverly", "isabella",
        "theresa", "diana", "natalie", "brittany", "charlotte", "marie", "kayla", "alexis",
        "lori", "mia", "chloe", "ella", "lily", "zoe", "ruby", "stella", "nora", "hazel",
        "ivy", "rose", "daisy", "fiona", "claire", "brooke", "paige", "quinn", "sadie",
        "maya", "leah", "naomi", "tara", "erica", "monica", "alicia", "veronica", "vanessa",
        "nadia", "layla", "aisha", "jasmine", "kate", "anne", "elena", "lara", "jill", "lynn",
        // Russian and Slavic, Latin transliteration
        "milena", "katya", "katia", "svetlana", "natasha", "natalia", "olga", "irina", "elena",
        "alena", "alyona", "alina", "tanya", "tatiana", "yulia", "yuliana", "ksenia",
        "anastasia", "daria", "darya", "masha", "vera", "nadezhda", "lyudmila", "ljudmila",
        "galina", "valentina", "zoya", "larisa", "marina", "polina", "sofia", "sofya",
        "viktoria", "ekaterina", "evgenia", "oksana", "alla", "inna", "lidiya", "raisa",
        "regina", "rimma", "tamara", "zhanna", "antonina", "alevtina", "vasilisa", "karina",
        "kristina", "milana", "nika", "nonna", "vladislava", "yana", "zarina", "sveta", "nina",
        "luba", "lyuba", "lubov", "lidia", "olesya", "toma",
        // Russian, Cyrillic
        "анна", "алла", "алина", "алиса", "алёна", "алена", "анастасия", "ангелина",
        "антонина", "валентина", "валерия", "варвара", "василиса", "вера", "вероника",
        "виктория", "влада", "владислава", "галина", "дарья", "диана", "ева", "евгения",
        "екатерина", "елена", "елизавета", "жанна", "зинаида", "зоя", "инна", "ирина",
        "карина", "кира", "кристина", "ксения", "лариса", "лидия", "лилия", "любовь",
        "людмила", "маргарита", "марина", "мария", "марья", "милана", "надежда", "наталья",
        "наталия", "нина", "нонна", "оксана", "олеся", "ольга", "полина", "раиса", "регина",
        "римма", "светлана", "соня", "софья", "софия", "станислава", "стелла", "таисия",
        "тамара", "татьяна", "ульяна", "эвелина", "эльвира", "эмма", "юлия", "яна",
        "ярослава", "милена", "катя", "наташа", "таня", "юля", "лена", "оля", "ира",
        "света", "маша", "даша", "настя", "люда", "галя", "рая", "надя",
        "мэри", "джейн", "элизабет", "сара", "эмили", "люси", "кейт", "элис", "джулия",
    };
}

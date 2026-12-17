using System.Text.RegularExpressions;
using RubyPdfPlayer.Core.Exercises;

namespace RubyPdfPlayer.Audio.Sentences;

/// <summary>
/// Splits a text into sentences. When it is not clear whether a period ends a sentence, the text is not split:
/// one long sentence is better for the listener than a pause in the middle of one.
/// </summary>
public static partial class SentenceSplitter
{
    // Abbreviations that are also names or normal words, such as "Max." or "Jan.", are left out on purpose.
    private static readonly HashSet<string> German = new(StringComparer.OrdinalIgnoreCase)
    {
        "bzw", "ca", "dr", "prof", "hr", "fr", "nr", "str", "tel", "st", "vgl", "inkl", "ggf", "evtl", "sog", "bspw",
        "zzgl", "mio", "mrd", "jh", "geb", "abs", "kap", "abb", "dipl", "feb", "aug", "sept", "okt", "nov", "dez",
        "z.b", "d.h", "u.a", "z.t", "o.ä", "i.d.r",
    };

    private static readonly HashSet<string> English = new(StringComparer.OrdinalIgnoreCase)
    {
        "mr", "mrs", "ms", "dr", "prof", "st", "vs", "approx", "jr", "sr", "e.g", "i.e", "u.s", "u.k",
    };

    private static readonly HashSet<string> Russian = new(StringComparer.OrdinalIgnoreCase)
    {
        "ул", "стр", "тел", "см", "ср", "напр", "руб", "коп", "тыс", "млн", "млрд", "проф", "доц", "акад",
        "гр", "т.е", "т.к", "т.н", "т", "е", "г", "д", "п", "н", "э",
    };

    public static IReadOnlyList<string> Split(string text, ExerciseLanguage language)
    {
        ArgumentNullException.ThrowIfNull(text);

        var sentences = new List<string>();
        foreach (var paragraph in ParagraphBreak().Split(text))
        {
            SplitParagraph(WhiteSpace().Replace(paragraph, " ").Trim(), language, sentences);
        }

        return sentences;
    }

    private static void SplitParagraph(string text, ExerciseLanguage language, List<string> sentences)
    {
        var first = sentences.Count;
        var start = 0;
        foreach (Match end in SentenceEnd().Matches(text))
        {
            var next = end.Index + end.Length;
            if (IsSentenceEnd(text, start, end, next, language))
            {
                Add(text[start..next]);
                start = next;
            }
        }

        Add(text[start..]);

        void Add(string part)
        {
            part = part.Trim();
            if (part.Any(char.IsLetterOrDigit))
            {
                sentences.Add(part);
            }
            else if (part.Length > 0 && sentences.Count > first)
            {
                // Only punctuation, such as a dash: there is nothing to say.
                sentences[^1] += " " + part;
            }
        }
    }

    private static bool IsSentenceEnd(string text, int start, Match end, int next, ExerciseLanguage language)
    {
        var following = text.AsSpan(next);
        var letter = following.IndexOfAnyExcept(" \"'„“”‚‘’«»()[]–—-¿¡…");
        if (letter < 0)
        {
            return true;
        }

        // "Ja!", sagt er. / auf … einigen
        if (char.IsLower(following[letter]))
        {
            return false;
        }

        if (end.Groups["mark"].Value != ".")
        {
            return true;
        }

        var before = text[start..end.Index];
        var word = before[(before.LastIndexOf(' ') + 1)..].TrimStart('"', '\'', '„', '“', '‚', '«', '(', '[');
        if (word.Length == 0)
        {
            return true;
        }

        if (word.All(c => char.IsDigit(c) || c == '.'))
        {
            // "1. Können wir …" is a list number. "am 3. Mai" and "am 3.5." are German dates, but "2026." ends a sentence.
            var lastNumber = word[(word.LastIndexOf('.') + 1)..];
            return before.Trim() != word && !(language == ExerciseLanguage.De && lastNumber.Length <= 2);
        }

        return language switch
        {
            ExerciseLanguage.De => !IsInitial(word) && !German.Contains(word),
            ExerciseLanguage.En => (word == "I" || !IsInitial(word)) && !English.Contains(word),
            // "и т. д." and "и т. п." can end a sentence.
            _ => RussianEtc().IsMatch(before) || (!(IsInitial(word) && char.IsUpper(word[0])) && !Russian.Contains(word)),
        };
    }

    /// <summary>One letter, as in "J. Weber" or "z. B.".</summary>
    private static bool IsInitial(string word) => word.Length == 1 && char.IsLetter(word[0]);

    [GeneratedRegex(@"(?:\r?\n[ \t]*){2,}")]
    private static partial Regex ParagraphBreak();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhiteSpace();

    // A mark, then closing quotes or brackets, then a space.
    [GeneratedRegex("""(?<mark>[.!?…]+)["'“”’»)\]]*(?= )""")]
    private static partial Regex SentenceEnd();

    [GeneratedRegex(@"\bт\. ?[дп]$", RegexOptions.IgnoreCase)]
    private static partial Regex RussianEtc();
}

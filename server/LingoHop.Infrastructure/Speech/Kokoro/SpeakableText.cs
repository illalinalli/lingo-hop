using System.Text;
using System.Text.RegularExpressions;

namespace LingoHop.Infrastructure.Speech.Kokoro;

/// <summary>
/// Rewrites a sentence so that Kokoro says all of it. The model only knows the words of its list
/// and silently leaves out everything else: a word in quotation marks, a learner's "goed", a name.
/// Unknown words are cut into pieces it knows, which comes close to how they sound.
/// </summary>
internal sealed partial class SpeakableText(IReadOnlySet<string> words)
{
    public static SpeakableText Load(params IEnumerable<string> lexicons) =>
        new(lexicons
            .SelectMany(File.ReadLines)
            .Select(line => line.Split(' ', 2)[0])
            .Where(word => word.Length > 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase));

    /// <summary>The sentence to hand to the model; empty when there is nothing to say.</summary>
    public string Rewrite(string sentence)
    {
        var text = sentence.Replace('’', '\'').Replace('‘', '\'');
        text = Dashes().Replace(text, ", ");
        text = Unspoken().Replace(text, " ");

        // Anything with a digit is left to the number rules, units and all: "7:30", "$5", "2nd".
        text = Word().Replace(text, match => Say(match.Value));
        text = Spaces().Replace(text, " ").Trim();
        return text.Any(char.IsAsciiLetterOrDigit) ? text : "";
    }

    private string Say(string word)
    {
        if (word.Any(char.IsAsciiDigit) || words.Contains(word))
        {
            return word;
        }

        // 'went' in single quotation marks; the apostrophe of "don't" is inside the word.
        var bare = word.Trim('\'', '-');
        if (bare.Length == 0 || words.Contains(bare))
        {
            return bare;
        }

        if (bare.Contains('-'))
        {
            return string.Join(' ', bare.Split('-', StringSplitOptions.RemoveEmptyEntries).Select(Say));
        }

        if (bare.EndsWith("'s", StringComparison.OrdinalIgnoreCase))
        {
            return Say(bare[..^2]) + " 's";
        }

        return string.Join(' ', Cut(bare.Replace("'", "")));
    }

    /// <summary>
    /// The cheapest way to put the word together. A lone letter is said by its name ("ell"), so it
    /// is the last resort; single letters are always known, so there is always a way.
    /// </summary>
    private IEnumerable<string> Cut(string word)
    {
        const int piecePrice = 10;
        const int letterPrice = 25;

        var best = new (int Price, int From)[word.Length + 1];
        for (var end = 1; end <= word.Length; end++)
        {
            best[end] = (int.MaxValue, 0);
            for (var from = 0; from < end; from++)
            {
                var length = end - from;
                if (length > 1 && !words.Contains(word[from..end]))
                {
                    continue;
                }

                var price = best[from].Price + (length == 1 ? letterPrice : piecePrice);
                if (price < best[end].Price)
                {
                    best[end] = (price, from);
                }
            }
        }

        var pieces = new Stack<string>();
        for (var end = word.Length; end > 0; end = best[end].From)
        {
            pieces.Push(word[best[end].From..end]);
        }

        return pieces;
    }

    [GeneratedRegex(@"\s*[–—]\s*|\s+-+\s+")]
    private static partial Regex Dashes();

    /// <summary>Everything but letters, digits, punctuation the voice follows and signs it can name.</summary>
    [GeneratedRegex(@"[^A-Za-z0-9\s.,!?;:'$€£%+=&@/-]")]
    private static partial Regex Unspoken();

    [GeneratedRegex(@"[A-Za-z0-9'-]+")]
    private static partial Regex Word();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}

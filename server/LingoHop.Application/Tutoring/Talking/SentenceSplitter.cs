using System.Text;

namespace LingoHop.Application.Tutoring.Talking;

/// <summary>
/// Cuts text that arrives piece by piece into sentences, each ready to be spoken while the next
/// one is still being written. Long sentences are cut at a comma: the voice makes a whole piece
/// before any of it is heard, so a long piece is a long silence.
/// </summary>
internal sealed class SentenceSplitter
{
    /// <summary>Text without an end in sight is cut at a space after this much, so the voice keeps going.</summary>
    private const int MaxLength = 200;

    /// <summary>Shorter parts stay together, because they sound better that way.</summary>
    private const int MinClauseLength = 40;

    private readonly StringBuilder _pending = new();

    /// <returns>The sentences <paramref name="piece"/> completed.</returns>
    public IReadOnlyList<string> Add(string piece)
    {
        List<string> sentences = [];
        foreach (var character in piece)
        {
            // In 'like "Hello!" to a friend' the sentence goes on after the quote; a capital tells.
            if (char.IsUpper(character) && EndsWithQuotedSentence() && Flush() is { } quoted)
            {
                sentences.Add(quoted);
            }

            // The space after the mark ends the sentence, so "3.5" and "..." stay whole.
            var ends = char.IsWhiteSpace(character)
                       && _pending.Length > 0
                       && (_pending[^1] is '.' or '!' or '?' or '…'
                           || (_pending[^1] is ',' or ';' or ':' or '—' && _pending.Length >= MinClauseLength)
                           || character == '\n'
                           || _pending.Length >= MaxLength);
            _pending.Append(character);
            if (ends && Flush() is { } sentence)
            {
                sentences.Add(sentence);
            }
        }

        return sentences;
    }

    private bool EndsWithQuotedSentence() =>
        _pending.Length > 3
        && char.IsWhiteSpace(_pending[^1])
        && _pending[^2] is '"' or '”' or '\'' or '’' or ')'
        && _pending[^3] is '.' or '!' or '?' or '…';

    /// <returns>What is left when no more text follows; <c>null</c> when nothing is.</returns>
    public string? Flush()
    {
        var rest = _pending.ToString().Trim();
        _pending.Clear();
        return rest.Length == 0 ? null : rest;
    }
}

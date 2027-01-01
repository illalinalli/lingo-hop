using LingoHop.Application.Abstractions.Speech;

namespace LingoHop.Application.Tutoring.Talking;

/// <summary>
/// One answer of the tutor while it is spoken: which text belongs to which stretch of audio, so
/// that the moment the learner's phone stopped playing tells what they heard.
/// </summary>
internal sealed class SpokenReply(int number, double? endOfTurnMs = null)
{
    /// <summary>A phone that reports the end this much early has still played the whole sentence.</summary>
    private const double ToleranceMs = 40;

    /// <summary>Speaking time per character assumed for a sentence whose audio is not complete yet.</summary>
    private const double MsPerCharacter = 65;

    private readonly List<Sentence> _sentences = [];

    /// <summary>Tells the answers of one conversation apart; late audio of an old one is dropped.</summary>
    public int Number { get; } = number;

    public ReplyTiming Timing { get; } = new(endOfTurnMs);

    /// <summary>No more sentences follow.</summary>
    public bool IsWritten { get; set; }

    /// <summary>The learner spoke over it: nothing more is played.</summary>
    public bool IsInterrupted { get; set; }

    /// <summary>How far the phone has played, as last reported.</summary>
    public double PlayedMs { get; set; }

    public double TotalMs => _sentences.Sum(sentence => sentence.DurationMs);

    public bool HasAudio => _sentences.Exists(sentence => sentence.DurationMs > 0);

    /// <summary>Whether all of the answer was played.</summary>
    public bool IsHeardCompletely =>
        IsWritten && _sentences.TrueForAll(sentence => sentence.IsComplete) && PlayedMs >= TotalMs - ToleranceMs;

    public void BeginSentence(string text) => _sentences.Add(new Sentence(text));

    public void AddAudio(int bytes) => _sentences[^1].DurationMs += SpeechOutputFormat.DurationMs(bytes);

    public void EndSentence() => _sentences[^1].IsComplete = true;

    /// <summary>
    /// The words played so far. Within a sentence it is estimated from the time, and only words
    /// that were finished count: better one word too few than one that was never said.
    /// </summary>
    public string HeardText()
    {
        List<string> heard = [];
        var left = PlayedMs;

        foreach (var sentence in _sentences)
        {
            if (sentence.IsComplete && left >= sentence.DurationMs - ToleranceMs)
            {
                heard.Add(sentence.Text);
                left -= sentence.DurationMs;
                continue;
            }

            if (sentence.DurationMs > 0 && left > 0)
            {
                var duration = sentence.IsComplete
                    ? sentence.DurationMs
                    : Math.Max(sentence.DurationMs, sentence.Text.Length * MsPerCharacter);
                var characters = (int)(Math.Min(left, sentence.DurationMs) / duration * sentence.Text.Length);
                var end = sentence.Text.LastIndexOf(' ', Math.Min(characters, sentence.Text.Length - 1));
                if (end > 0)
                {
                    heard.Add(sentence.Text[..end]);
                }
            }

            break;
        }

        return string.Join(' ', heard);
    }

    private sealed class Sentence(string text)
    {
        public string Text { get; } = text;

        public double DurationMs { get; set; }

        public bool IsComplete { get; set; }
    }
}

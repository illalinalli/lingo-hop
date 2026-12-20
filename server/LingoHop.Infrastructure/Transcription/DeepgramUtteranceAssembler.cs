using System.Text.Json.Serialization;
using LingoHop.Application.Abstractions.Transcription;

namespace LingoHop.Infrastructure.Transcription;

/// <summary>
/// Turns Deepgram's live results into utterances. Deepgram finalises a stream in short pieces
/// (<c>is_final</c>) every few seconds, mid-sentence; an utterance is over when it says so
/// with <c>speech_final</c>, or with an <c>UtteranceEnd</c> message after a gap in the words.
/// Finalised pieces are collected until then and handed on as one utterance per speaker run.
/// Meanwhile the utterance in progress - collected pieces plus the latest interim guess - is
/// reported as it changes.
/// </summary>
internal sealed class DeepgramUtteranceAssembler
{
    private readonly List<DeepgramLiveWord> _finalised = [];
    private IReadOnlyList<DeepgramLiveWord> _interim = [];
    private string _reportedInterim = string.Empty;

    /// <summary>A <c>Results</c> message arrived.</summary>
    public IReadOnlyList<LiveTranscriptEvent> OnResults(
        IReadOnlyList<DeepgramLiveWord> words,
        bool isFinal,
        bool speechFinal)
    {
        if (!isFinal)
        {
            _interim = words;
            return ReportInterim();
        }

        _finalised.AddRange(words);
        _interim = [];
        return speechFinal ? Flush() : ReportInterim();
    }

    /// <summary>An <c>UtteranceEnd</c> message arrived: the words stopped for a while.</summary>
    public IReadOnlyList<LiveTranscriptEvent> OnUtteranceEnd() => Flush();

    /// <summary>The stream is over: whatever was finalised becomes the last utterance.</summary>
    public IReadOnlyList<LiveTranscriptEvent> Finish() => Flush();

    private List<LiveTranscriptEvent> ReportInterim()
    {
        var words = _finalised.Count == 0 ? _interim : [.. _finalised, .. _interim];
        var text = Join(words);
        if (text == _reportedInterim)
        {
            return [];
        }

        _reportedInterim = text;
        return [new LiveInterimTranscript(words.Count == 0 ? 0 : SpeakerOf(words[^1]), text)];
    }

    private List<LiveTranscriptEvent> Flush()
    {
        List<LiveTranscriptEvent> events = [];

        var start = 0;
        while (start < _finalised.Count)
        {
            var speaker = SpeakerOf(_finalised[start]);
            var end = start;
            while (end + 1 < _finalised.Count && SpeakerOf(_finalised[end + 1]) == speaker)
            {
                end++;
            }

            var run = _finalised.GetRange(start, end - start + 1);
            var text = Join(run);
            if (text.Length > 0)
            {
                var startMs = ToMilliseconds(run[0].Start);
                events.Add(new LiveFinalTranscript(new TranscribedUtterance(
                    speaker,
                    text,
                    startMs,
                    Math.Max(startMs, ToMilliseconds(run[^1].End)))));
            }

            start = end + 1;
        }

        _finalised.Clear();
        _interim = [];

        // The line in progress has become final lines (or came to nothing): clear it.
        if (_reportedInterim.Length > 0)
        {
            _reportedInterim = string.Empty;
            events.Add(new LiveInterimTranscript(0, string.Empty));
        }

        return events;
    }

    private static int SpeakerOf(DeepgramLiveWord word) => Math.Max(0, word.Speaker ?? 0);

    private static string Join(IEnumerable<DeepgramLiveWord> words) =>
        string.Join(' ', words
            .Select(word => (word.PunctuatedWord ?? word.Word)?.Trim())
            .Where(text => !string.IsNullOrEmpty(text)));

    private static int ToMilliseconds(double seconds) =>
        (int)Math.Clamp(Math.Round(seconds * 1000), 0, int.MaxValue);
}

/// <summary>A recognised word in a live result; times are seconds from the start of the stream.</summary>
internal sealed record DeepgramLiveWord(
    [property: JsonPropertyName("word")] string? Word,
    [property: JsonPropertyName("punctuated_word")] string? PunctuatedWord,
    [property: JsonPropertyName("start")] double Start,
    [property: JsonPropertyName("end")] double End,
    [property: JsonPropertyName("speaker")] int? Speaker);

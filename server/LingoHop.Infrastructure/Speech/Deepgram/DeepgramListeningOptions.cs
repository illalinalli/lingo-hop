using System.ComponentModel.DataAnnotations;

namespace LingoHop.Infrastructure.Speech.Deepgram;

/// <summary>
/// Bound from the <c>Tutor:Deepgram</c> configuration section. The API key and the address come
/// from the <c>Deepgram</c> section, shared with transcription.
/// </summary>
public sealed class DeepgramListeningOptions
{
    public const string SectionName = "Tutor:Deepgram";

    /// <summary>
    /// Listens with Deepgram, which costs money for every minute of a conversation. Its own switch:
    /// a key that is there for transcription must not turn this on by itself.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>A Flux model, see https://developers.deepgram.com/docs/flux/quickstart.</summary>
    [Required]
    public string Model { get; set; } = "flux-general-en";

    /// <summary>
    /// How sure Deepgram must be that the learner finished. Above its default of 0.7, because
    /// learners stop in the middle of a sentence to look for a word.
    /// </summary>
    [Range(0.5, 1)]
    public double EndOfTurnConfidence { get; set; } = 0.8;

    /// <summary>Silence that ends the turn however unfinished it sounds.</summary>
    [Range(500, 60_000)]
    public int EndOfTurnSilenceMs { get; set; } = 7000;

    /// <summary>Lets Deepgram keep the learners' voices to train its models. Can be cheaper.</summary>
    public bool AllowTraining { get; set; }
}

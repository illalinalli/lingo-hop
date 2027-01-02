using System.ComponentModel.DataAnnotations;

namespace LingoHop.Infrastructure.Speech.Deepgram;

/// <summary>
/// Bound from the <c>Tutor:DeepgramVoice</c> configuration section. The API key and the address
/// come from the <c>Deepgram</c> section, shared with transcription.
/// </summary>
public sealed class DeepgramVoiceOptions
{
    public const string SectionName = "Tutor:DeepgramVoice";

    /// <summary>
    /// Speaks with Deepgram instead of Kokoro, which costs money for every character. Its own
    /// switch: a key that is there for transcription must not turn this on by itself.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>A voice, see https://developers.deepgram.com/docs/tts-models.</summary>
    [Required]
    public string Model { get; set; } = "aura-2-thalia-en";

    /// <summary>1 is normal; learners follow a little slower speech more easily.</summary>
    [Range(0.7, 1.5)]
    public double Speed { get; set; } = 0.9;
}

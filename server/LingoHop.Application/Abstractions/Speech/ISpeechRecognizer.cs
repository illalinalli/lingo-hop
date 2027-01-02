namespace LingoHop.Application.Abstractions.Speech;

/// <summary>
/// Turns what one person says into text, turn by turn. The only place that knows which service
/// listens.
/// </summary>
public interface ISpeechRecognizer
{
    /// <summary>Whether the service is set up on this server (for example, has an API key).</summary>
    bool IsAvailable { get; }

    /// <summary>Does not really understand what is said, which the learner is told.</summary>
    bool IsFake { get; }

    /// <exception cref="SpeechFailedException">The service could not be reached or refused.</exception>
    Task<ISpeechRecognition> OpenAsync(CancellationToken cancellationToken = default);
}

/// <summary>The audio a recognizer takes: 16 kHz, 16-bit signed little-endian PCM, mono.</summary>
public static class SpeechInputFormat
{
    public const int SampleRate = 16_000;

    /// <summary>Largest chunk of audio accepted in one piece: one second.</summary>
    public const int MaxChunkBytes = SampleRate * sizeof(short);
}

/// <summary>
/// One open recognition. Audio goes in from one task while another reads the events.
/// </summary>
public interface ISpeechRecognition : IAsyncDisposable
{
    /// <exception cref="SpeechFailedException">The connection broke.</exception>
    Task SendAudioAsync(ReadOnlyMemory<byte> audio, CancellationToken cancellationToken = default);

    /// <summary>
    /// No more audio follows; the events run out once the last words are recognised. Safe to call
    /// more than once; never throws.
    /// </summary>
    Task CompleteAsync();

    /// <exception cref="SpeechFailedException">The connection broke.</exception>
    IAsyncEnumerable<SpeechHeard> ReadEventsAsync(CancellationToken cancellationToken = default);
}

/// <summary>Something a recognizer heard.</summary>
public abstract record SpeechHeard;

/// <summary>
/// The person began to speak. Comes as early as the recognizer can tell: it is what interrupts
/// the tutor.
/// </summary>
public sealed record SpeechStarted : SpeechHeard;

/// <summary>The turn in progress as recognised so far; replaces the previous one.</summary>
public sealed record SpeechInProgress(string Text) : SpeechHeard;

/// <summary>The person finished their turn. Empty when it was only noise.</summary>
public sealed record SpeechFinished(string Text) : SpeechHeard;

/// <summary>A speech service failed, listening or speaking.</summary>
public sealed class SpeechFailedException(string message, Exception? innerException = null)
    : Exception(message, innerException);

namespace LingoHop.Application.Abstractions.Transcription;

/// <summary>
/// Transcribes speech while it is spoken, telling the speakers apart. The audio is passed
/// through and never kept.
/// </summary>
public interface ILiveTranscriptionService
{
    /// <summary>Whether the service is set up on this server (for example, has an API key).</summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Opens a stream for English speech sent as <see cref="LiveAudioFormat"/>.
    /// </summary>
    /// <exception cref="TranscriptionFailedException">The service could not be reached or refused.</exception>
    Task<ILiveTranscriptionStream> OpenAsync(CancellationToken cancellationToken = default);
}

/// <summary>The audio a live stream takes: 16 kHz, 16-bit signed little-endian PCM, mono.</summary>
public static class LiveAudioFormat
{
    public const int SampleRate = 16_000;

    public const int Channels = 1;

    /// <summary>Largest chunk of audio accepted in one piece: one second.</summary>
    public const int MaxChunkBytes = SampleRate * Channels * sizeof(short);
}

/// <summary>
/// One live transcription. Audio goes in with <see cref="SendAudioAsync"/> from one task,
/// while another reads <see cref="ReadEventsAsync"/>. <see cref="CompleteAsync"/> says the
/// audio is over; the events then run out once the last of it is transcribed.
/// </summary>
public interface ILiveTranscriptionStream : IAsyncDisposable
{
    /// <exception cref="TranscriptionFailedException">The stream broke.</exception>
    Task SendAudioAsync(ReadOnlyMemory<byte> audio, CancellationToken cancellationToken = default);

    /// <summary>No more audio follows. Safe to call more than once; never throws.</summary>
    Task CompleteAsync();

    /// <summary>What was recognised, until the stream ends.</summary>
    /// <exception cref="TranscriptionFailedException">The stream broke.</exception>
    IAsyncEnumerable<LiveTranscriptEvent> ReadEventsAsync(CancellationToken cancellationToken = default);
}

/// <summary>Something a live stream recognised.</summary>
public abstract record LiveTranscriptEvent;

/// <summary>The utterance in progress as recognised so far; replaces the previous one.</summary>
/// <param name="Speaker">Zero-based speaker number; the speaker of the latest word.</param>
/// <param name="Text">Empty when nothing is being said.</param>
public sealed record LiveInterimTranscript(int Speaker, string Text) : LiveTranscriptEvent;

/// <summary>A finished utterance by one speaker; it will not change any more.</summary>
/// <param name="Utterance">Times are offsets from the start of the stream.</param>
public sealed record LiveFinalTranscript(TranscribedUtterance Utterance) : LiveTranscriptEvent;

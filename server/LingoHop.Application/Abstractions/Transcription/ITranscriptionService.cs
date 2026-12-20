namespace LingoHop.Application.Abstractions.Transcription;

/// <summary>
/// Turns a recorded conversation into text split by speaker. The recording is streamed
/// through and never kept.
/// </summary>
public interface ITranscriptionService
{
    /// <summary>Whether the service is set up on this server (for example, has an API key).</summary>
    bool IsAvailable { get; }

    /// <summary>Transcribes English speech in <paramref name="audio"/>, telling the speakers apart.</summary>
    /// <param name="audio">The recording; read once, from its current position.</param>
    /// <param name="contentType">Its MIME type, e.g. <c>audio/webm</c>.</param>
    /// <param name="cancellationToken">Stops waiting for the service.</param>
    /// <exception cref="TranscriptionFailedException">The service could not transcribe it.</exception>
    Task<IReadOnlyList<TranscribedUtterance>> TranscribeAsync(
        Stream audio,
        string contentType,
        CancellationToken cancellationToken = default);
}

/// <summary>One stretch of speech by one speaker.</summary>
/// <param name="Speaker">Zero-based speaker number the service assigned; stable within one recording.</param>
/// <param name="Text">What was said.</param>
/// <param name="StartMs">Offset from the start of the recording, in milliseconds.</param>
/// <param name="EndMs">Offset where the speech ends, in milliseconds.</param>
public sealed record TranscribedUtterance(int Speaker, string Text, int StartMs, int EndMs);

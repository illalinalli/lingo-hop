namespace LingoHop.Application.Abstractions.Transcription;

/// <summary>
/// Thrown by <see cref="ITranscriptionService"/> when a recording could not be transcribed:
/// the service was unreachable, refused the request or answered with something unreadable.
/// </summary>
public sealed class TranscriptionFailedException : Exception
{
    public TranscriptionFailedException(string message) : base(message)
    {
    }

    public TranscriptionFailedException(string message, Exception innerException) : base(message, innerException)
    {
    }
}

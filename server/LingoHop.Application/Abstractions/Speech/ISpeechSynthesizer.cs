namespace LingoHop.Application.Abstractions.Speech;

/// <summary>Reads text aloud. The only place that knows which voice speaks.</summary>
public interface ISpeechSynthesizer
{
    /// <summary>Whether the service is set up on this server (for example, has an API key).</summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Speaks one sentence in <see cref="SpeechOutputFormat"/>, piece by piece, so it can be heard
    /// before it is complete. Cancel to stop.
    /// </summary>
    /// <exception cref="SpeechFailedException">The service could not speak, or broke off.</exception>
    IAsyncEnumerable<byte[]> SpeakAsync(string sentence, CancellationToken cancellationToken = default);
}

/// <summary>The audio a voice produces: 24 kHz, 16-bit signed little-endian PCM, mono.</summary>
public static class SpeechOutputFormat
{
    public const int SampleRate = 24_000;

    public static double DurationMs(long bytes) => bytes * 1000d / (SampleRate * sizeof(short));
}

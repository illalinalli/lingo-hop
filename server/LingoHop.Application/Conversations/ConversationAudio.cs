namespace LingoHop.Application.Conversations;

/// <summary>What a conversation recording may be.</summary>
public static class ConversationAudio
{
    /// <summary>Largest recording accepted: 25 MB.</summary>
    public const long MaxBytes = 25L * 1024 * 1024;

    /// <summary>
    /// Containers browsers record with <c>MediaRecorder</c> (WebM/Ogg in Chrome and Firefox,
    /// MP4 in Safari) plus the usual audio files. Some browsers label audio-only WebM/MP4 as video.
    /// </summary>
    private static readonly HashSet<string> SupportedMediaTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "audio/webm",
        "audio/ogg",
        "audio/mp4",
        "audio/x-m4a",
        "audio/aac",
        "audio/mpeg",
        "audio/wav",
        "audio/x-wav",
        "audio/flac",
        "video/webm",
        "video/mp4",
    };

    /// <summary>Whether <paramref name="contentType"/> (parameters such as <c>codecs</c> allowed) is accepted.</summary>
    public static bool IsSupported(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType))
        {
            return false;
        }

        var mediaType = contentType.Split(';', 2)[0].Trim();
        return SupportedMediaTypes.Contains(mediaType);
    }
}

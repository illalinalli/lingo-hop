using System.ComponentModel.DataAnnotations;

namespace LingoHop.Infrastructure.Transcription;

/// <summary>Bound from the <c>Deepgram</c> configuration section.</summary>
public sealed class DeepgramOptions
{
    public const string SectionName = "Deepgram";

    /// <summary>
    /// Deepgram API key. Keep it out of source control - use an environment variable
    /// (<c>Deepgram__ApiKey</c>) or a user-secret. Empty turns transcription off.
    /// </summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Base address of the Deepgram API.</summary>
    [Required]
    [Url]
    public string BaseUrl { get; set; } = "https://api.deepgram.com/";

    /// <summary>Speech model, see https://developers.deepgram.com/docs/models-languages-overview.</summary>
    [Required]
    public string Model { get; set; } = "nova-3";

    /// <summary>
    /// Diarization model version, sent as <c>diarize_version</c>. Deepgram's default diarizer
    /// needs a lot of speech per person and returns short conversations (a few dozen words) as a
    /// single speaker; <c>latest</c> separates two voices even in a dozen words. Empty leaves
    /// the choice to Deepgram.
    /// </summary>
    public string DiarizeVersion { get; set; } = "latest";

    /// <summary>
    /// How long to wait for a transcript. Deepgram answers pre-recorded requests synchronously,
    /// and a long recording can take a while.
    /// </summary>
    [Range(typeof(TimeSpan), "00:00:10", "00:10:00")]
    public TimeSpan Timeout { get; set; } = TimeSpan.FromMinutes(3);

    public bool HasApiKey => !string.IsNullOrWhiteSpace(ApiKey);
}

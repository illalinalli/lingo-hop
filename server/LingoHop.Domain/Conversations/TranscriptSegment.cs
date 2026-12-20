using LingoHop.Domain.Common;

namespace LingoHop.Domain.Conversations;

/// <summary>
/// One stretch of speech by one speaker, as diarization split the recording.
/// Times are offsets from the start of the recording.
/// </summary>
public sealed class TranscriptSegment : Entity
{
    /// <summary>Longest speaker label stored, e.g. <c>Speaker 12</c>.</summary>
    public const int MaxSpeakerLabelLength = 32;

    internal TranscriptSegment(
        Guid id,
        Guid sessionId,
        string speakerLabel,
        string text,
        int startMs,
        int endMs)
        : base(id)
    {
        DomainException.Require(sessionId != Guid.Empty, "A transcript segment must belong to a session.");
        DomainException.Require(!string.IsNullOrWhiteSpace(speakerLabel), "A transcript segment needs a speaker.");
        DomainException.Require(
            speakerLabel.Length <= MaxSpeakerLabelLength,
            $"A speaker label is at most {MaxSpeakerLabelLength} characters.");
        DomainException.Require(!string.IsNullOrWhiteSpace(text), "A transcript segment needs text.");
        DomainException.Require(startMs >= 0, "A transcript segment cannot start before the recording.");
        DomainException.Require(endMs >= startMs, "A transcript segment cannot end before it starts.");

        SessionId = sessionId;
        SpeakerLabel = speakerLabel.Trim();
        Text = text.Trim();
        StartMs = startMs;
        EndMs = endMs;
    }

    private TranscriptSegment()
    {
        // EF Core materialisation.
        SpeakerLabel = null!;
        Text = null!;
    }

    public Guid SessionId { get; private set; }

    public string SpeakerLabel { get; private set; }

    public string Text { get; private set; }

    public int StartMs { get; private set; }

    public int EndMs { get; private set; }
}

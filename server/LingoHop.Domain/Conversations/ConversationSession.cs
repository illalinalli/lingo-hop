using LingoHop.Domain.Common;

namespace LingoHop.Domain.Conversations;

/// <summary>
/// Aggregate root for one conversation practice: the learners who talked, and the transcript
/// of their recording split by speaker. The recording itself is never kept - only its text.
/// </summary>
public sealed class ConversationSession : AggregateRoot
{
    /// <summary>Friends the owner can invite on top of themselves.</summary>
    public const int MinInvitedParticipants = 1;

    /// <inheritdoc cref="MinInvitedParticipants"/>
    public const int MaxInvitedParticipants = 3;

    private readonly List<SessionParticipant> _participants = [];
    private readonly List<TranscriptSegment> _segments = [];

    private ConversationSession(Guid id, Guid ownerUserId, DateTimeOffset createdAtUtc)
        : base(id)
    {
        DomainException.Require(ownerUserId != Guid.Empty, "A conversation must have an owner.");
        OwnerUserId = ownerUserId;
        Status = ConversationSessionStatus.Open;
        CreatedAtUtc = createdAtUtc;
    }

    private ConversationSession()
    {
        // EF Core materialisation.
    }

    public Guid OwnerUserId { get; private set; }

    public ConversationSessionStatus Status { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    /// <summary>Everyone in the conversation, the owner included.</summary>
    public IReadOnlyList<SessionParticipant> Participants => _participants;

    /// <summary>The transcript, in no particular order - see <see cref="Transcript"/>.</summary>
    public IReadOnlyList<TranscriptSegment> Segments => _segments;

    /// <summary>The transcript in the order it was spoken.</summary>
    public IEnumerable<TranscriptSegment> Transcript =>
        _segments.OrderBy(segment => segment.StartMs).ThenBy(segment => segment.EndMs);

    /// <summary>
    /// Whether a recording can be sent now: before the first one, or again after a failure.
    /// </summary>
    public bool CanAcceptRecording =>
        Status is ConversationSessionStatus.Open or ConversationSessionStatus.Failed;

    /// <summary>
    /// Opens a conversation between <paramref name="ownerUserId"/> and the learners they invited.
    /// That the invited learners are the owner's friends is checked by the caller, which can see
    /// the friendships; this aggregate only knows ids.
    /// </summary>
    public static ConversationSession Start(
        Guid ownerUserId,
        IReadOnlyCollection<Guid> invitedUserIds,
        DateTimeOffset nowUtc)
    {
        var invited = invitedUserIds.Distinct().ToList();

        DomainException.Require(
            invited.Count == invitedUserIds.Count,
            "A learner can be invited to a conversation only once.");
        DomainException.Require(
            invited.Count is >= MinInvitedParticipants and <= MaxInvitedParticipants,
            $"Invite between {MinInvitedParticipants} and {MaxInvitedParticipants} friends to a conversation.");
        DomainException.Require(
            !invited.Contains(ownerUserId),
            "The owner is already part of the conversation.");

        var session = new ConversationSession(Guid.CreateVersion7(), ownerUserId, nowUtc);
        session._participants.Add(new SessionParticipant(session.Id, ownerUserId, nowUtc));
        foreach (var userId in invited)
        {
            session._participants.Add(new SessionParticipant(session.Id, userId, nowUtc));
        }

        return session;
    }

    /// <summary>
    /// Whether live transcription can start: before anything was recorded, after a failed
    /// upload, or to pick up a live stream that was cut off. That nobody else is streaming it
    /// at the moment is for the caller to know.
    /// </summary>
    public bool CanStartLive => CanAcceptRecording || Status == ConversationSessionStatus.Live;

    /// <summary>Where the transcript so far ends, in milliseconds; 0 when it is empty.</summary>
    public int TranscriptEndMs => _segments.Count == 0 ? 0 : _segments.Max(segment => segment.EndMs);

    public bool HasParticipant(Guid userId) => _participants.Any(participant => participant.UserId == userId);

    public bool IsOwnedBy(Guid userId) => OwnerUserId == userId;

    /// <summary>A recording arrived and transcription starts.</summary>
    public void BeginProcessing()
    {
        DomainException.Require(
            CanAcceptRecording,
            Status == ConversationSessionStatus.Ready
                ? "This conversation already has a transcript."
                : "This conversation's recording is already being transcribed.");

        Status = ConversationSessionStatus.Processing;
    }

    /// <summary>Stores the transcript and makes the session ready.</summary>
    public void CompleteTranscription(IReadOnlyList<TranscriptLine> lines)
    {
        DomainException.Require(
            Status == ConversationSessionStatus.Processing,
            "Only a conversation being transcribed can receive a transcript.");

        // Built first, so a line that breaks a rule does not leave half a transcript behind.
        var segments = lines
            .Select(line => new TranscriptSegment(
                Guid.CreateVersion7(),
                Id,
                line.SpeakerLabel,
                line.Text,
                line.StartMs,
                line.EndMs))
            .ToList();

        _segments.Clear();
        _segments.AddRange(segments);

        Status = ConversationSessionStatus.Ready;
    }

    /// <summary>
    /// Live transcription starts. A stream that was cut off is continued: what it already
    /// transcribed is kept, and new utterances are added after it.
    /// </summary>
    public void StartLive()
    {
        DomainException.Require(
            CanStartLive,
            Status == ConversationSessionStatus.Ready
                ? "This conversation already has a transcript."
                : "This conversation's recording is already being transcribed.");

        Status = ConversationSessionStatus.Live;
    }

    /// <summary>Adds one final utterance of the live stream to the transcript.</summary>
    public TranscriptSegment AddLiveUtterance(TranscriptLine line)
    {
        DomainException.Require(
            Status == ConversationSessionStatus.Live,
            "Only a conversation being transcribed live can receive live utterances.");

        var segment = new TranscriptSegment(
            Guid.CreateVersion7(),
            Id,
            line.SpeakerLabel,
            line.Text,
            line.StartMs,
            line.EndMs);
        _segments.Add(segment);
        return segment;
    }

    /// <summary>
    /// The live stream stopped. With anything said the transcript is ready; with nothing, the
    /// conversation is open again, so tapping Live and then Stop does not use it up.
    /// </summary>
    public void EndLive()
    {
        DomainException.Require(
            Status == ConversationSessionStatus.Live,
            "Only a conversation being transcribed live can stop being live.");

        Status = _segments.Count > 0 ? ConversationSessionStatus.Ready : ConversationSessionStatus.Open;
    }

    /// <summary>Transcription did not work out; the recording can be sent again.</summary>
    public void FailTranscription()
    {
        DomainException.Require(
            Status == ConversationSessionStatus.Processing,
            "Only a conversation being transcribed can fail.");

        Status = ConversationSessionStatus.Failed;
    }
}

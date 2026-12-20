using LingoHop.Domain.Common;

namespace LingoHop.Domain.Conversations;

/// <summary>
/// A learner taking part in a <see cref="ConversationSession"/>. Identified by the pair
/// (<see cref="SessionId"/>, <see cref="UserId"/>), so a learner joins a session at most once.
/// Reached only through the session.
/// </summary>
public sealed class SessionParticipant
{
    internal SessionParticipant(Guid sessionId, Guid userId, DateTimeOffset joinedAtUtc)
    {
        DomainException.Require(sessionId != Guid.Empty, "A participant must belong to a session.");
        DomainException.Require(userId != Guid.Empty, "A participant must be a learner.");

        SessionId = sessionId;
        UserId = userId;
        JoinedAtUtc = joinedAtUtc;
    }

    private SessionParticipant()
    {
        // EF Core materialisation.
    }

    public Guid SessionId { get; private set; }

    public Guid UserId { get; private set; }

    /// <summary>
    /// The diarization speaker this learner was matched to, e.g. <c>Speaker 1</c>;
    /// <c>null</c> until someone says which voice is theirs.
    /// </summary>
    public string? SpeakerLabel { get; private set; }

    public DateTimeOffset JoinedAtUtc { get; private set; }
}

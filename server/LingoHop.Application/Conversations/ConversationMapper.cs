using LingoHop.Application.Conversations.Dtos;
using LingoHop.Application.Friends;
using LingoHop.Domain.Conversations;
using LingoHop.Domain.Users;

namespace LingoHop.Application.Conversations;

/// <summary>Hand-written projections for the conversation feature.</summary>
internal static class ConversationMapper
{
    /// <summary>The label a diarized speaker number gets: zero-based 0 becomes <c>Speaker 1</c>.</summary>
    public static string SpeakerLabelFor(int speaker) => $"Speaker {speaker + 1}";

    public static ConversationSummaryDto ToSummaryDto(
        this ConversationSession session,
        IReadOnlyDictionary<Guid, User> users) => new()
    {
        Id = session.Id,
        OwnerUserId = session.OwnerUserId,
        Status = session.Status.ToString(),
        CreatedAtUtc = session.CreatedAtUtc,
        Participants = session.ToParticipantDtos(users),
    };

    public static ConversationDto ToDto(
        this ConversationSession session,
        IReadOnlyDictionary<Guid, User> users) => new()
    {
        Id = session.Id,
        OwnerUserId = session.OwnerUserId,
        Status = session.Status.ToString(),
        CreatedAtUtc = session.CreatedAtUtc,
        Participants = session.ToParticipantDtos(users),
        Segments =
        [
            .. session.Transcript.Select(segment => new TranscriptSegmentDto
            {
                Id = segment.Id,
                SpeakerLabel = segment.SpeakerLabel,
                Text = segment.Text,
                StartMs = segment.StartMs,
                EndMs = segment.EndMs,
            }),
        ],
    };

    /// <summary>Owner first, then the others in the order they joined.</summary>
    private static IReadOnlyList<ConversationParticipantDto> ToParticipantDtos(
        this ConversationSession session,
        IReadOnlyDictionary<Guid, User> users) =>
    [
        .. session.Participants
            .Where(participant => users.ContainsKey(participant.UserId))
            .OrderByDescending(participant => participant.UserId == session.OwnerUserId)
            .ThenBy(participant => participant.JoinedAtUtc)
            .Select(participant => new ConversationParticipantDto
            {
                User = users[participant.UserId].ToSummaryDto(),
                IsOwner = participant.UserId == session.OwnerUserId,
                SpeakerLabel = participant.SpeakerLabel,
                JoinedAtUtc = participant.JoinedAtUtc,
            }),
    ];
}

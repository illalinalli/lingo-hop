namespace LingoHop.Application.Friends.Dtos;

/// <summary>A friend request still waiting for an answer.</summary>
public sealed record FriendRequestDto
{
    public required Guid Id { get; init; }

    /// <summary>The learner on the other side: the sender for incoming, the recipient for outgoing.</summary>
    public required UserSummaryDto User { get; init; }

    public required DateTimeOffset CreatedAtUtc { get; init; }
}

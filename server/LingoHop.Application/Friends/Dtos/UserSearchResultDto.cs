namespace LingoHop.Application.Friends.Dtos;

/// <summary>A learner found by search, with what the viewer can do about them.</summary>
public sealed record UserSearchResultDto
{
    public required UserSummaryDto User { get; init; }

    /// <summary>One of <c>None</c>, <c>Friend</c>, <c>RequestSent</c>, <c>RequestReceived</c>.</summary>
    public required string Relation { get; init; }

    /// <summary>The friendship or request between the two, when there is one.</summary>
    public Guid? FriendshipId { get; init; }
}

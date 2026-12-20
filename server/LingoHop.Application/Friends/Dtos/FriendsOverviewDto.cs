namespace LingoHop.Application.Friends.Dtos;

/// <summary>Everything the friends screen shows.</summary>
public sealed record FriendsOverviewDto
{
    public required IReadOnlyList<FriendDto> Friends { get; init; }

    /// <summary>Requests other learners sent to the viewer.</summary>
    public required IReadOnlyList<FriendRequestDto> IncomingRequests { get; init; }

    /// <summary>Requests the viewer sent that have not been accepted.</summary>
    public required IReadOnlyList<FriendRequestDto> OutgoingRequests { get; init; }
}

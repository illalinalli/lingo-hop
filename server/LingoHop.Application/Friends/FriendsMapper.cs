using LingoHop.Application.Friends.Dtos;
using LingoHop.Domain.Friends;
using LingoHop.Domain.Users;

namespace LingoHop.Application.Friends;

/// <summary>Hand-written projections for the friends feature.</summary>
internal static class FriendsMapper
{
    public static UserSummaryDto ToSummaryDto(this User user) => new()
    {
        Id = user.Id,
        DisplayName = user.Profile.DisplayName,
        FirstName = user.Profile.FirstName,
        LastName = user.Profile.LastName,
        Username = user.Profile.Username,
    };

    public static FriendDto ToFriendDto(this Friendship friendship, User other) => new()
    {
        FriendshipId = friendship.Id,
        User = other.ToSummaryDto(),
        CreatedAtUtc = friendship.CreatedAtUtc,
    };

    public static FriendRequestDto ToRequestDto(this Friendship friendship, User other) => new()
    {
        Id = friendship.Id,
        User = other.ToSummaryDto(),
        CreatedAtUtc = friendship.CreatedAtUtc,
    };

    public static UserSearchResultDto ToSearchResultDto(this User user, Friendship? friendship, Guid viewerId) => new()
    {
        User = user.ToSummaryDto(),
        Relation = friendship.RelationFor(viewerId).ToString(),
        FriendshipId = friendship?.Id,
    };

    /// <summary>
    /// What <paramref name="viewerId"/> sees. A refusal is never shown to the requester, and the
    /// learner who refused simply sees no relation, so they can still change their mind.
    /// </summary>
    public static FriendRelation RelationFor(this Friendship? friendship, Guid viewerId) => friendship switch
    {
        null => FriendRelation.None,
        { Status: FriendshipStatus.Accepted } => FriendRelation.Friend,
        _ when friendship.RequesterId == viewerId => FriendRelation.RequestSent,
        { Status: FriendshipStatus.Pending } => FriendRelation.RequestReceived,
        _ => FriendRelation.None,
    };
}

using LingoHop.Application.Abstractions;
using LingoHop.Application.Common;
using LingoHop.Application.Friends.Dtos;
using LingoHop.Domain.Friends;
using LingoHop.Domain.Users;

namespace LingoHop.Application.Friends.UseCases;

/// <summary>The viewer's friends together with the requests waiting in both directions.</summary>
public sealed class GetFriendsUseCase(
    ICurrentLearner currentLearner,
    IUserRepository users,
    IFriendshipRepository friendships)
{
    public async Task<Result<FriendsOverviewDto>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var viewer = await currentLearner.GetAsync(cancellationToken);
        var mine = await friendships.ListInvolvingAsync(viewer.Id, cancellationToken);

        var others = (await users.ListByIdsAsync(
                [.. mine.Select(friendship => friendship.OtherThan(viewer.Id)).Distinct()],
                cancellationToken))
            .ToDictionary(user => user.Id);

        List<FriendDto> friends = [];
        List<FriendRequestDto> incoming = [];
        List<FriendRequestDto> outgoing = [];

        foreach (var friendship in mine)
        {
            if (!others.TryGetValue(friendship.OtherThan(viewer.Id), out var other))
            {
                continue;
            }

            switch (friendship.RelationFor(viewer.Id))
            {
                case FriendRelation.Friend:
                    friends.Add(friendship.ToFriendDto(other));
                    break;
                case FriendRelation.RequestReceived:
                    incoming.Add(friendship.ToRequestDto(other));
                    break;
                case FriendRelation.RequestSent:
                    outgoing.Add(friendship.ToRequestDto(other));
                    break;
            }
        }

        return new FriendsOverviewDto
        {
            Friends = [.. friends.OrderBy(friend => friend.User.DisplayName, StringComparer.CurrentCultureIgnoreCase)],
            IncomingRequests = incoming,
            OutgoingRequests = outgoing,
        };
    }
}

using LingoHop.Application.Abstractions;
using LingoHop.Application.Common;
using LingoHop.Application.Friends.Dtos;
using LingoHop.Domain.Friends;
using LingoHop.Domain.Users;

namespace LingoHop.Application.Friends.UseCases;

/// <param name="UserId">The learner to send the request to.</param>
public sealed record SendFriendRequestCommand(Guid UserId);

/// <summary>
/// Asks another learner to be friends. If they already asked the viewer - or the viewer once
/// declined them - this accepts instead, since both sides now want it.
/// </summary>
public sealed class SendFriendRequestUseCase(
    ICurrentLearner currentLearner,
    IUserRepository users,
    IFriendshipRepository friendships,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public async Task<Result<UserSearchResultDto>> ExecuteAsync(
        SendFriendRequestCommand command,
        CancellationToken cancellationToken = default)
    {
        var viewer = await currentLearner.GetAsync(cancellationToken);
        if (command.UserId == viewer.Id)
        {
            return FriendErrors.CannotBefriendSelf();
        }

        var other = await users.FindByIdAsync(command.UserId, cancellationToken);
        if (other is null)
        {
            return FriendErrors.UserNotFound(command.UserId);
        }

        var friendship = await friendships.FindBetweenAsync(viewer.Id, other.Id, cancellationToken);
        if (friendship is null)
        {
            friendship = Friendship.Request(viewer.Id, other.Id, clock.UtcNow);
            friendships.Add(friendship);
        }
        else if (friendship.IsAccepted)
        {
            return FriendErrors.AlreadyFriends();
        }
        else if (friendship.RequesterId == viewer.Id)
        {
            return FriendErrors.RequestAlreadySent();
        }
        else
        {
            friendship.Accept(viewer.Id);
        }

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException)
        {
            // The other learner (or a double tap) created the pair's friendship in the meantime;
            // the database's one-friendship-per-pair index refused this one.
            return FriendErrors.FriendshipChangedConcurrently();
        }

        return other.ToSearchResultDto(friendship, viewer.Id);
    }
}

using LingoHop.Application.Abstractions;
using LingoHop.Application.Common;
using LingoHop.Application.Friends.Dtos;
using LingoHop.Domain.Friends;
using LingoHop.Domain.Users;

namespace LingoHop.Application.Friends.UseCases;

/// <summary>The addressee of a friend request says yes.</summary>
public sealed class AcceptFriendRequestUseCase(
    ICurrentLearner currentLearner,
    IUserRepository users,
    IFriendshipRepository friendships,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<FriendDto>> ExecuteAsync(Guid requestId, CancellationToken cancellationToken = default)
    {
        var viewer = await currentLearner.GetAsync(cancellationToken);

        var friendship = await friendships.FindByIdAsync(requestId, cancellationToken);
        if (friendship is null || !friendship.Involves(viewer.Id))
        {
            return FriendErrors.RequestNotFound(requestId);
        }

        if (friendship.AddresseeId != viewer.Id)
        {
            return FriendErrors.NotTheAddressee();
        }

        if (friendship.IsAccepted)
        {
            return FriendErrors.RequestAlreadyAnswered();
        }

        var requester = await users.FindByIdAsync(friendship.RequesterId, cancellationToken);
        if (requester is null)
        {
            return FriendErrors.RequestNotFound(requestId);
        }

        friendship.Accept(viewer.Id);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return friendship.ToFriendDto(requester);
    }
}

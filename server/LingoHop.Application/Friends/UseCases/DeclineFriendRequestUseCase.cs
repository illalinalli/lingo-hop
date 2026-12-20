using LingoHop.Application.Abstractions;
using LingoHop.Application.Common;
using LingoHop.Domain.Friends;

namespace LingoHop.Application.Friends.UseCases;

/// <summary>
/// The addressee of a friend request says no. The requester is not told: to them the request
/// stays "sent", so a refusal never becomes a notification.
/// </summary>
public sealed class DeclineFriendRequestUseCase(
    ICurrentLearner currentLearner,
    IFriendshipRepository friendships,
    IUnitOfWork unitOfWork)
{
    public async Task<Result> ExecuteAsync(Guid requestId, CancellationToken cancellationToken = default)
    {
        var viewer = await currentLearner.GetAsync(cancellationToken);

        var friendship = await friendships.FindByIdAsync(requestId, cancellationToken);
        if (friendship is null || !friendship.Involves(viewer.Id))
        {
            return Result.Failure(FriendErrors.RequestNotFound(requestId));
        }

        if (friendship.AddresseeId != viewer.Id)
        {
            return Result.Failure(FriendErrors.NotTheAddressee());
        }

        if (friendship.Status != FriendshipStatus.Pending)
        {
            return Result.Failure(FriendErrors.RequestAlreadyAnswered());
        }

        friendship.Decline(viewer.Id);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

using LingoHop.Application.Abstractions;
using LingoHop.Application.Common;
using LingoHop.Domain.Friends;

namespace LingoHop.Application.Friends.UseCases;

/// <summary>
/// Ends a friendship. The record is deleted rather than kept, so either learner can send a
/// fresh request later.
/// </summary>
public sealed class RemoveFriendUseCase(
    ICurrentLearner currentLearner,
    IFriendshipRepository friendships,
    IUnitOfWork unitOfWork)
{
    public async Task<Result> ExecuteAsync(Guid friendUserId, CancellationToken cancellationToken = default)
    {
        var viewer = await currentLearner.GetAsync(cancellationToken);

        var friendship = await friendships.FindBetweenAsync(viewer.Id, friendUserId, cancellationToken);
        if (friendship is null || !friendship.IsAccepted)
        {
            return Result.Failure(FriendErrors.NotFriends(friendUserId));
        }

        friendships.Remove(friendship);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

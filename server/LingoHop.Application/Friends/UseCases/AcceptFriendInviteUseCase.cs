using LingoHop.Application.Abstractions;
using LingoHop.Application.Abstractions.Security;
using LingoHop.Application.Common;
using LingoHop.Application.Friends.Dtos;
using LingoHop.Domain.Friends;
using LingoHop.Domain.Users;

namespace LingoHop.Application.Friends.UseCases;

/// <summary>
/// The mini app was opened from someone's invite link: makes the two learners friends straight
/// away, with no request to answer.
/// </summary>
/// <remarks>
/// The invite code is read from the signed <c>start_param</c> of the launch payload rather than
/// from the request body. The code is random and can be regenerated, so only people the inviter
/// actually sent a link to can use it. Telegram keeps the parameter for the whole visit, so
/// calling this again is harmless.
/// </remarks>
public sealed class AcceptFriendInviteUseCase(
    ICurrentLearner currentLearner,
    ICurrentTelegramUser currentTelegramUser,
    IUserRepository users,
    IFriendshipRepository friendships,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public async Task<Result<FriendDto>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        if (!FriendInvite.TryReadCode(currentTelegramUser.Identity.StartParam, out var code) || code is null)
        {
            return FriendErrors.NoInvite();
        }

        var viewer = await currentLearner.GetAsync(cancellationToken);

        var inviter = await users.FindByInviteCodeAsync(code, cancellationToken);
        if (inviter is null)
        {
            return FriendErrors.InviteNotFound();
        }

        if (inviter.Id == viewer.Id)
        {
            return FriendErrors.OwnInvite();
        }

        var friendship = await friendships.FindBetweenAsync(inviter.Id, viewer.Id, cancellationToken);
        if (friendship is null)
        {
            friendship = Friendship.FromInvite(inviter.Id, viewer.Id, clock.UtcNow);
            friendships.Add(friendship);
        }
        else
        {
            friendship.ConfirmThroughInvite();
        }

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException)
        {
            // A parallel request created the pair's friendship first.
            return FriendErrors.FriendshipChangedConcurrently();
        }

        return friendship.ToFriendDto(inviter);
    }
}

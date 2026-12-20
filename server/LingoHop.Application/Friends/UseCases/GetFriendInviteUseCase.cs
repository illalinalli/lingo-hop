using LingoHop.Application.Abstractions;
using LingoHop.Application.Common;
using LingoHop.Application.Friends.Dtos;

namespace LingoHop.Application.Friends.UseCases;

/// <summary>
/// The viewer's personal "Invite to LingoHop" link. The invite code behind it is created the
/// first time the learner asks for a link.
/// </summary>
public sealed class GetFriendInviteUseCase(
    ICurrentLearner currentLearner,
    IMiniAppLinks links,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<FriendInviteDto>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var viewer = await currentLearner.GetAsync(cancellationToken);

        if (viewer.EnsureInviteCode())
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return FriendInviteLink.Build(viewer, links);
    }
}

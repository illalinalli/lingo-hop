using LingoHop.Application.Abstractions;
using LingoHop.Application.Common;
using LingoHop.Application.Friends.Dtos;

namespace LingoHop.Application.Friends.UseCases;

/// <summary>
/// Gives the viewer a new invite code. Links shared before stop working - for when a link
/// ended up somewhere it should not have.
/// </summary>
public sealed class RegenerateFriendInviteUseCase(
    ICurrentLearner currentLearner,
    IMiniAppLinks links,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<FriendInviteDto>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var viewer = await currentLearner.GetAsync(cancellationToken);

        viewer.RegenerateInviteCode();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return FriendInviteLink.Build(viewer, links);
    }
}

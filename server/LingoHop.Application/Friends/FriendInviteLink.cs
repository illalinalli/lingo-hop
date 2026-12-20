using LingoHop.Application.Abstractions;
using LingoHop.Application.Common;
using LingoHop.Application.Friends.Dtos;
using LingoHop.Domain.Users;

namespace LingoHop.Application.Friends;

/// <summary>Turns a learner's invite code into the shareable mini app link.</summary>
internal static class FriendInviteLink
{
    public static Result<FriendInviteDto> Build(User user, IMiniAppLinks links)
    {
        var code = user.InviteCode
                   ?? throw new InvalidOperationException("The learner has no invite code yet.");

        var startParam = FriendInvite.ToStartParam(code);
        var url = links.StartAppLink(startParam);

        return url is null
            ? FriendErrors.InviteLinksUnavailable()
            : new FriendInviteDto { Url = url, StartParam = startParam };
    }
}

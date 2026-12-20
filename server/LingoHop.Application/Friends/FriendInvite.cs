using LingoHop.Domain.Users;

namespace LingoHop.Application.Friends;

/// <summary>
/// The <c>startapp</c> value of an invite link: <c>friend_&lt;invite code&gt;</c>.
/// Telegram allows up to 64 characters from <c>[A-Za-z0-9_-]</c>; prefix plus code is 29.
/// </summary>
public static class FriendInvite
{
    public const string StartParamPrefix = "friend_";

    public static string ToStartParam(InviteCode code) => StartParamPrefix + code.Value;

    public static bool TryReadCode(string? startParam, out InviteCode? code)
    {
        code = null;
        if (startParam is null || !startParam.StartsWith(StartParamPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        var value = startParam[StartParamPrefix.Length..];
        if (!InviteCode.IsWellFormed(value))
        {
            return false;
        }

        code = InviteCode.Create(value);
        return true;
    }
}

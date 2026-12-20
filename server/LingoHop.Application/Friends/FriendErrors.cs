using LingoHop.Application.Common;

namespace LingoHop.Application.Friends;

/// <summary>Failures the friend use cases can return, in one place.</summary>
public static class FriendErrors
{
    public static Error UserNotFound(Guid userId) =>
        Error.NotFound("user.not_found", $"User {userId} was not found.");

    public static Error SearchTooShort(int minLength) =>
        Error.Validation("user.search_too_short", $"Type at least {minLength} characters to search.");

    public static Error CannotBefriendSelf() =>
        Error.Validation("friends.self", "You cannot add yourself as a friend.");

    public static Error AlreadyFriends() =>
        Error.Conflict("friends.already_friends", "You are already friends.");

    public static Error RequestAlreadySent() =>
        Error.Conflict("friends.request_already_sent", "You have already sent a friend request.");

    public static Error RequestNotFound(Guid requestId) =>
        Error.NotFound("friends.request_not_found", $"Friend request {requestId} was not found.");

    public static Error NotTheAddressee() =>
        Error.Forbidden("friends.not_addressee", "Only the person you asked can answer this request.");

    public static Error RequestAlreadyAnswered() =>
        Error.Conflict("friends.request_already_answered", "This friend request was already answered.");

    public static Error NotFriends(Guid userId) =>
        Error.NotFound("friends.not_friends", $"User {userId} is not in your friends.");

    public static Error NoInvite() =>
        Error.Validation("friends.no_invite", "The app was not opened from a friend invite link.");

    public static Error OwnInvite() =>
        Error.Validation("friends.own_invite", "This is your own invite link - share it with a friend.");

    public static Error InviteNotFound() =>
        Error.NotFound("friends.invite_not_found", "This invite link is no longer valid - ask for a new one.");

    /// <summary>Another request created the friendship between the same two learners first.</summary>
    public static Error FriendshipChangedConcurrently() =>
        Error.Conflict(
            "friends.concurrent_change",
            "You two already have a friendship or a request in progress. Refresh and try again.");

    public static Error InviteLinksUnavailable() =>
        Error.NotFound("friends.invite_unavailable", "Invite links are not set up on this server.");
}

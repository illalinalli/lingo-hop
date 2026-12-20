namespace LingoHop.Domain.Friends;

/// <summary>Where a friendship between two learners stands.</summary>
public enum FriendshipStatus
{
    /// <summary>The requester asked; the addressee has not answered yet.</summary>
    Pending,

    /// <summary>Both learners are friends.</summary>
    Accepted,

    /// <summary>The addressee said no. The requester still sees the request as sent.</summary>
    Declined,
}

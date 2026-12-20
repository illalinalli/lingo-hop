using LingoHop.Domain.Common;

namespace LingoHop.Domain.Friends;

/// <summary>
/// The relationship between two learners, from the first request onwards. There is at most one
/// per pair, whichever of the two asked first: answering, re-asking and joining through an
/// invite link all move this one record through its <see cref="FriendshipStatus"/> values.
/// </summary>
public sealed class Friendship : AggregateRoot
{
    private Friendship(
        Guid id,
        Guid requesterId,
        Guid addresseeId,
        FriendshipStatus status,
        DateTimeOffset createdAtUtc)
        : base(id)
    {
        DomainException.Require(requesterId != Guid.Empty, "A friendship needs a requester.");
        DomainException.Require(addresseeId != Guid.Empty, "A friendship needs an addressee.");
        DomainException.Require(requesterId != addresseeId, "Learners cannot befriend themselves.");

        RequesterId = requesterId;
        AddresseeId = addresseeId;
        Status = status;
        CreatedAtUtc = createdAtUtc;
    }

    private Friendship()
    {
        // EF Core materialisation.
    }

    /// <summary>The learner who sent the request (or shared the invite link).</summary>
    public Guid RequesterId { get; private set; }

    /// <summary>The learner who was asked.</summary>
    public Guid AddresseeId { get; private set; }

    public FriendshipStatus Status { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public bool IsAccepted => Status == FriendshipStatus.Accepted;

    /// <summary>A friend request from <paramref name="requesterId"/> awaiting an answer.</summary>
    public static Friendship Request(Guid requesterId, Guid addresseeId, DateTimeOffset nowUtc) =>
        new(Guid.CreateVersion7(), requesterId, addresseeId, FriendshipStatus.Pending, nowUtc);

    /// <summary>
    /// A friendship that needs no answer: <paramref name="addresseeId"/> opened the invite link
    /// <paramref name="inviterId"/> shared, which is consent from both sides.
    /// </summary>
    public static Friendship FromInvite(Guid inviterId, Guid addresseeId, DateTimeOffset nowUtc) =>
        new(Guid.CreateVersion7(), inviterId, addresseeId, FriendshipStatus.Accepted, nowUtc);

    public bool Involves(Guid userId) => RequesterId == userId || AddresseeId == userId;

    /// <summary>The learner on the other side of the friendship from <paramref name="userId"/>.</summary>
    public Guid OtherThan(Guid userId)
    {
        DomainException.Require(Involves(userId), "The learner is not part of this friendship.");
        return userId == RequesterId ? AddresseeId : RequesterId;
    }

    /// <summary>
    /// The addressee says yes - also to a request they declined earlier, when they change their
    /// mind and ask the requester themselves.
    /// </summary>
    public void Accept(Guid byUserId)
    {
        DomainException.Require(byUserId == AddresseeId, "Only the addressee can accept a friend request.");
        DomainException.Require(Status != FriendshipStatus.Accepted, "The friend request was already accepted.");

        Status = FriendshipStatus.Accepted;
    }

    /// <summary>The addressee says no.</summary>
    public void Decline(Guid byUserId)
    {
        DomainException.Require(byUserId == AddresseeId, "Only the addressee can decline a friend request.");
        DomainException.Require(Status == FriendshipStatus.Pending, "Only a pending friend request can be declined.");

        Status = FriendshipStatus.Declined;
    }

    /// <summary>
    /// Either learner opened the other's invite link: whatever the earlier state, they are friends
    /// now. Idempotent, because Telegram keeps the link's parameter for the whole visit.
    /// </summary>
    public void ConfirmThroughInvite()
    {
        Status = FriendshipStatus.Accepted;
    }
}

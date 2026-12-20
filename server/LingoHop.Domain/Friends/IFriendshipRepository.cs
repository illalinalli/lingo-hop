namespace LingoHop.Domain.Friends;

/// <summary>Persistence contract for the <see cref="Friendship"/> aggregate.</summary>
public interface IFriendshipRepository
{
    Task<Friendship?> FindByIdAsync(Guid friendshipId, CancellationToken cancellationToken = default);

    /// <summary>The friendship between two learners, in whichever direction it was requested.</summary>
    Task<Friendship?> FindBetweenAsync(Guid userId, Guid otherUserId, CancellationToken cancellationToken = default);

    /// <summary>Every friendship and request that involves <paramref name="userId"/>, newest first.</summary>
    Task<IReadOnlyList<Friendship>> ListInvolvingAsync(Guid userId, CancellationToken cancellationToken = default);

    void Add(Friendship friendship);

    void Remove(Friendship friendship);
}

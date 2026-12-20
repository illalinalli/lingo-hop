using LingoHop.Domain.Friends;
using Microsoft.EntityFrameworkCore;

namespace LingoHop.Infrastructure.Persistence.Repositories;

internal sealed class FriendshipRepository(LingoHopDbContext context) : IFriendshipRepository
{
    public Task<Friendship?> FindByIdAsync(Guid friendshipId, CancellationToken cancellationToken = default) =>
        context.Friendships.FirstOrDefaultAsync(friendship => friendship.Id == friendshipId, cancellationToken);

    public Task<Friendship?> FindBetweenAsync(
        Guid userId,
        Guid otherUserId,
        CancellationToken cancellationToken = default) =>
        context.Friendships.FirstOrDefaultAsync(
            friendship =>
                (friendship.RequesterId == userId && friendship.AddresseeId == otherUserId) ||
                (friendship.RequesterId == otherUserId && friendship.AddresseeId == userId),
            cancellationToken);

    public async Task<IReadOnlyList<Friendship>> ListInvolvingAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        await context.Friendships
            .Where(friendship => friendship.RequesterId == userId || friendship.AddresseeId == userId)
            .OrderByDescending(friendship => friendship.CreatedAtUtc)
            .ToListAsync(cancellationToken);

    public void Add(Friendship friendship) => context.Friendships.Add(friendship);

    public void Remove(Friendship friendship) => context.Friendships.Remove(friendship);
}

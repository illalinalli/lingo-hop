using LingoHop.Domain.Tutoring;
using Microsoft.EntityFrameworkCore;

namespace LingoHop.Infrastructure.Persistence.Repositories;

internal sealed class TutorSessionRepository(LingoHopDbContext context) : ITutorSessionRepository
{
    public Task<TutorSession?> FindByIdAsync(Guid sessionId, CancellationToken cancellationToken = default) =>
        context.TutorSessions
            .Include(session => session.Turns)
            .FirstOrDefaultAsync(session => session.Id == sessionId, cancellationToken);

    public async Task<IReadOnlyList<TutorSession>> ListByOwnerAsync(
        Guid ownerUserId,
        int limit,
        CancellationToken cancellationToken = default) =>
        await context.TutorSessions
            .AsNoTracking()
            .Where(session => session.OwnerUserId == ownerUserId)
            .OrderByDescending(session => session.LastTurnAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public void Add(TutorSession session) => context.TutorSessions.Add(session);

    public void Remove(TutorSession session) => context.TutorSessions.Remove(session);
}

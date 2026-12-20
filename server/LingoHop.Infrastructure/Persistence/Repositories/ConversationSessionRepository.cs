using LingoHop.Domain.Conversations;
using Microsoft.EntityFrameworkCore;

namespace LingoHop.Infrastructure.Persistence.Repositories;

internal sealed class ConversationSessionRepository(LingoHopDbContext context) : IConversationSessionRepository
{
    public Task<ConversationSession?> FindByIdAsync(Guid sessionId, CancellationToken cancellationToken = default) =>
        context.ConversationSessions
            .Include(session => session.Participants)
            .Include(session => session.Segments)
            .AsSplitQuery()
            .FirstOrDefaultAsync(session => session.Id == sessionId, cancellationToken);

    public async Task<IReadOnlyList<ConversationSession>> ListForParticipantAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        await context.ConversationSessions
            .AsNoTracking()
            .Include(session => session.Participants)
            .Where(session => session.Participants.Any(participant => participant.UserId == userId))
            .OrderByDescending(session => session.CreatedAtUtc)
            .ToListAsync(cancellationToken);

    public void Add(ConversationSession session) => context.ConversationSessions.Add(session);
}

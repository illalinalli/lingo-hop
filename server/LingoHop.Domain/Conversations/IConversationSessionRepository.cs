namespace LingoHop.Domain.Conversations;

/// <summary>Persistence contract for the <see cref="ConversationSession"/> aggregate.</summary>
public interface IConversationSessionRepository
{
    /// <summary>Loads a session with its participants and its transcript.</summary>
    Task<ConversationSession?> FindByIdAsync(Guid sessionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sessions <paramref name="userId"/> takes part in, newest first, with their participants
    /// but without transcripts. For reading only: the results are not tracked for saving.
    /// </summary>
    Task<IReadOnlyList<ConversationSession>> ListForParticipantAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    void Add(ConversationSession session);
}

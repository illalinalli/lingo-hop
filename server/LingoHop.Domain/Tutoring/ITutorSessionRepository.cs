namespace LingoHop.Domain.Tutoring;

/// <summary>Persistence contract for the <see cref="TutorSession"/> aggregate.</summary>
public interface ITutorSessionRepository
{
    /// <summary>Loads a conversation with all its turns.</summary>
    Task<TutorSession?> FindByIdAsync(Guid sessionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The learner's latest conversations, most recently used first, without turns. For reading
    /// only: the results are not tracked for saving.
    /// </summary>
    Task<IReadOnlyList<TutorSession>> ListByOwnerAsync(
        Guid ownerUserId,
        int limit,
        CancellationToken cancellationToken = default);

    void Add(TutorSession session);

    void Remove(TutorSession session);
}

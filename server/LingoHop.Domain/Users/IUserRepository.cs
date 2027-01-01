namespace LingoHop.Domain.Users;

/// <summary>
/// Persistence contract for the <see cref="User"/> aggregate.
/// Declared in the Domain layer, implemented by Infrastructure (dependency inversion).
/// </summary>
public interface IUserRepository
{
    Task<User?> FindByTelegramIdAsync(TelegramUserId telegramId, CancellationToken cancellationToken = default);

    Task<User?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<User?> FindByInviteCodeAsync(InviteCode inviteCode, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<User>> ListByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);

    /// <summary>
    /// Learners whose username, first name, last name or full name contains
    /// <paramref name="text"/> (case-insensitive), or whose Telegram id equals
    /// <paramref name="telegramId"/> when one is given.
    /// </summary>
    Task<IReadOnlyList<User>> SearchAsync(
        string text,
        long? telegramId,
        Guid excludedUserId,
        int limit,
        CancellationToken cancellationToken = default);

    void Add(User user);

    /// <summary>Forgets a user that was added but could not be saved.</summary>
    void Discard(User user);
}

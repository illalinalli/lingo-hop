using LingoHop.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace LingoHop.Infrastructure.Persistence.Repositories;

internal sealed class UserRepository(LingoHopDbContext context) : IUserRepository
{
    /// <summary>Escape character for LIKE patterns built from user input.</summary>
    private const string LikeEscape = "\\";

    public Task<User?> FindByTelegramIdAsync(
        TelegramUserId telegramId,
        CancellationToken cancellationToken = default) =>
        context.Users.FirstOrDefaultAsync(user => user.TelegramId == telegramId, cancellationToken);

    public Task<User?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Users.FirstOrDefaultAsync(user => user.Id == id, cancellationToken);

    public Task<User?> FindByInviteCodeAsync(
        InviteCode inviteCode,
        CancellationToken cancellationToken = default) =>
        context.Users.FirstOrDefaultAsync(user => user.InviteCode == inviteCode, cancellationToken);

    public async Task<IReadOnlyList<User>> ListByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await context.Users
            .Where(user => ids.Contains(user.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<User>> SearchAsync(
        string text,
        long? telegramId,
        Guid excludedUserId,
        int limit,
        CancellationToken cancellationToken = default)
    {
        var pattern = $"%{EscapeLike(text)}%";
        var exactTelegramId = telegramId is > 0 ? TelegramUserId.Create(telegramId.Value) : null;

        return await context.Users
            .Where(user => user.Id != excludedUserId)
            .Where(user =>
                (exactTelegramId != null && user.TelegramId == exactTelegramId) ||
                EF.Functions.ILike(user.Profile.Username!, pattern, LikeEscape) ||
                EF.Functions.ILike(user.Profile.FirstName, pattern, LikeEscape) ||
                EF.Functions.ILike(user.Profile.LastName!, pattern, LikeEscape) ||
                EF.Functions.ILike(user.Profile.FirstName + " " + user.Profile.LastName, pattern, LikeEscape))
            .OrderBy(user => user.Profile.FirstName)
            .ThenBy(user => user.Profile.LastName)
            .ThenBy(user => user.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public void Add(User user) => context.Users.Add(user);

    public void Discard(User user) => context.Entry(user).State = EntityState.Detached;

    /// <summary>Makes LIKE wildcards typed by the learner match literally.</summary>
    private static string EscapeLike(string value) => value
        .Replace(LikeEscape, LikeEscape + LikeEscape, StringComparison.Ordinal)
        .Replace("%", LikeEscape + "%", StringComparison.Ordinal)
        .Replace("_", LikeEscape + "_", StringComparison.Ordinal);
}

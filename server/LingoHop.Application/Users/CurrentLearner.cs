using LingoHop.Application.Abstractions;
using LingoHop.Application.Abstractions.Security;
using LingoHop.Domain.Users;

namespace LingoHop.Application.Users;

/// <summary>
/// Maps the verified Telegram identity of the request onto a <see cref="User"/> aggregate,
/// registering it on the very first launch. Scoped, so one request resolves the user once.
/// </summary>
internal sealed class CurrentLearner(
    ICurrentTelegramUser currentTelegramUser,
    IUserRepository users,
    IUnitOfWork unitOfWork,
    IClock clock) : ICurrentLearner
{
    private User? _cached;

    public async Task<User> GetAsync(CancellationToken cancellationToken = default)
    {
        if (_cached is not null)
        {
            return _cached;
        }

        var identity = currentTelegramUser.Identity;
        var telegramId = TelegramUserId.Create(identity.TelegramUserId);
        var profile = TelegramProfile.Create(
            identity.FirstName,
            identity.LastName,
            identity.Username,
            identity.LanguageCode);

        var user = await users.FindByTelegramIdAsync(telegramId, cancellationToken);
        if (user is null)
        {
            user = await RegisterAsync(telegramId, profile, cancellationToken);
        }
        else if (user.RefreshProfile(profile))
        {
            // Telegram names and usernames change. Persist the new copy straight away, even on
            // read-only requests, so search always finds people by what they are called today.
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        _cached = user;
        return user;
    }

    /// <summary>
    /// The first screen sends several requests at once, and each of them may find no user yet.
    /// One wins the insert; the others use the user it created.
    /// </summary>
    private async Task<User> RegisterAsync(
        TelegramUserId telegramId,
        TelegramProfile profile,
        CancellationToken cancellationToken)
    {
        var user = User.Register(telegramId, profile, clock.UtcNow);
        users.Add(user);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return user;
        }
        catch (UniqueConstraintViolationException)
        {
            // Otherwise the next save of this request would try to insert it again.
            users.Discard(user);

            var registered = await users.FindByTelegramIdAsync(telegramId, cancellationToken);
            if (registered is null)
            {
                throw;
            }

            return registered;
        }
    }
}

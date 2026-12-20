using LingoHop.Application.Abstractions;
using LingoHop.Application.Common;
using LingoHop.Application.Friends.Dtos;
using LingoHop.Domain.Friends;
using LingoHop.Domain.Users;

namespace LingoHop.Application.Friends.UseCases;

/// <summary>
/// Finds other learners by @username, Telegram id, or first/last name, and says how each one
/// relates to the viewer. The viewer never appears in their own results.
/// </summary>
public sealed class SearchUsersUseCase(
    ICurrentLearner currentLearner,
    IUserRepository users,
    IFriendshipRepository friendships)
{
    public const int MinQueryLength = 3;

    public const int MaxResults = 20;

    public async Task<Result<IReadOnlyList<UserSearchResultDto>>> ExecuteAsync(
        string? query,
        CancellationToken cancellationToken = default)
    {
        // "@alina" and "alina" mean the same thing.
        var text = (query ?? string.Empty).Trim().TrimStart('@').Trim();
        if (text.Length < MinQueryLength)
        {
            return FriendErrors.SearchTooShort(MinQueryLength);
        }

        var viewer = await currentLearner.GetAsync(cancellationToken);
        long? telegramId = long.TryParse(text, out var parsed) && parsed > 0 ? parsed : null;

        var found = await users.SearchAsync(text, telegramId, viewer.Id, MaxResults, cancellationToken);

        var mine = await friendships.ListInvolvingAsync(viewer.Id, cancellationToken);
        var byOtherUser = mine.ToDictionary(friendship => friendship.OtherThan(viewer.Id));

        return Result.Success<IReadOnlyList<UserSearchResultDto>>(
        [
            .. found.Select(user => user.ToSearchResultDto(byOtherUser.GetValueOrDefault(user.Id), viewer.Id)),
        ]);
    }
}

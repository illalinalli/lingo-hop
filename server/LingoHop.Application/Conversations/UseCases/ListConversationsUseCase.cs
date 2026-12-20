using LingoHop.Application.Abstractions;
using LingoHop.Application.Common;
using LingoHop.Application.Conversations.Dtos;
using LingoHop.Domain.Conversations;
using LingoHop.Domain.Users;

namespace LingoHop.Application.Conversations.UseCases;

/// <summary>Every conversation the caller takes part in - their own and ones friends started - newest first.</summary>
public sealed class ListConversationsUseCase(
    ICurrentLearner currentLearner,
    IUserRepository users,
    IConversationSessionRepository conversations)
{
    public async Task<Result<IReadOnlyList<ConversationSummaryDto>>> ExecuteAsync(
        CancellationToken cancellationToken = default)
    {
        var viewer = await currentLearner.GetAsync(cancellationToken);
        var sessions = await conversations.ListForParticipantAsync(viewer.Id, cancellationToken);

        var people = (await users.ListByIdsAsync(
                [.. sessions.SelectMany(session => session.Participants).Select(p => p.UserId).Distinct()],
                cancellationToken))
            .ToDictionary(user => user.Id);

        return Result.Success<IReadOnlyList<ConversationSummaryDto>>(
            [.. sessions.Select(session => session.ToSummaryDto(people))]);
    }
}

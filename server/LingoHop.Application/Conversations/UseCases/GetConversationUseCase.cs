using LingoHop.Application.Abstractions;
using LingoHop.Application.Common;
using LingoHop.Application.Conversations.Dtos;
using LingoHop.Domain.Conversations;
using LingoHop.Domain.Users;

namespace LingoHop.Application.Conversations.UseCases;

/// <summary>
/// A conversation with its participants and transcript. Only participants can read it;
/// everyone else is told it does not exist.
/// </summary>
public sealed class GetConversationUseCase(
    ICurrentLearner currentLearner,
    IUserRepository users,
    IConversationSessionRepository conversations)
{
    public async Task<Result<ConversationDto>> ExecuteAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        var viewer = await currentLearner.GetAsync(cancellationToken);

        var session = await conversations.FindByIdAsync(sessionId, cancellationToken);
        if (session is null || !session.HasParticipant(viewer.Id))
        {
            return ConversationErrors.NotFound(sessionId);
        }

        var people = (await users.ListByIdsAsync([.. session.Participants.Select(p => p.UserId)], cancellationToken))
            .ToDictionary(user => user.Id);

        return session.ToDto(people);
    }
}

using LingoHop.Application.Abstractions;
using LingoHop.Application.Common;
using LingoHop.Domain.Conversations;

namespace LingoHop.Application.Conversations.UseCases;

/// <summary>
/// Whether the caller may connect to a conversation's live stream: only its participants may.
/// Everyone else is told it does not exist, as with reading it.
/// </summary>
public sealed class CheckLiveConversationAccessUseCase(
    ICurrentLearner currentLearner,
    IConversationSessionRepository conversations)
{
    public async Task<Result> ExecuteAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        var viewer = await currentLearner.GetAsync(cancellationToken);

        var session = await conversations.FindByIdAsync(sessionId, cancellationToken);
        return session is not null && session.HasParticipant(viewer.Id)
            ? Result.Success()
            : Result.Failure(ConversationErrors.NotFound(sessionId));
    }
}

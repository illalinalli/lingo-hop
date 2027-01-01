using LingoHop.Application.Abstractions;
using LingoHop.Application.Common;
using LingoHop.Application.Conversations.Dtos;
using LingoHop.Domain.Conversations;
using LingoHop.Domain.Users;

namespace LingoHop.Application.Conversations.UseCases;

/// <summary>
/// A conversation with its participants and transcript. Only participants can read it;
/// everyone else is told it does not exist.
/// <para>
/// Reading also frees a conversation whose upload was interrupted: without that, a server
/// restart in the middle of a transcription would leave it in <c>Processing</c> for good.
/// </para>
/// </summary>
public sealed class GetConversationUseCase(
    ICurrentLearner currentLearner,
    IUserRepository users,
    IConversationSessionRepository conversations,
    ActiveTranscriptionRegistry registry,
    IUnitOfWork unitOfWork)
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

        var conversation = session.ToDto(people);

        if (session.Status != ConversationSessionStatus.Processing || !registry.TryClaim(sessionId))
        {
            return conversation;
        }

        // Stored as being transcribed, but nobody is doing it: let the learner send it again.
        try
        {
            session.FailTranscription();
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return session.ToDto(people);
        }
        catch (ConcurrencyConflictException)
        {
            // It finished between being read and being claimed. The client keeps asking while
            // it sees Processing, so the next read shows the transcript.
            return conversation;
        }
        finally
        {
            registry.Release(sessionId);
        }
    }
}

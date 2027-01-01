using LingoHop.Application.Abstractions;
using LingoHop.Application.Common;
using LingoHop.Domain.Tutoring;

namespace LingoHop.Application.Tutoring.UseCases;

/// <summary>Deletes one of the learner's conversations with everything that was said.</summary>
public sealed class DeleteTutorSessionUseCase(
    ICurrentLearner currentLearner,
    ITutorSessionRepository sessions,
    ActiveTutorTalks talks,
    IUnitOfWork unitOfWork)
{
    public async Task<Result> ExecuteAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        var learner = await currentLearner.GetAsync(cancellationToken);

        // Not while it may be the one being talked in: the next turn would have nowhere to go.
        if (!talks.TryClaim(learner.Id))
        {
            return Result.Failure(TutorErrors.AlreadyTalking());
        }

        try
        {
            var session = await sessions.FindByIdAsync(sessionId, cancellationToken);
            if (session is null || !session.IsOwnedBy(learner.Id))
            {
                return Result.Failure(TutorErrors.NotFound(sessionId));
            }

            sessions.Remove(session);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        finally
        {
            talks.Release(learner.Id);
        }
    }
}

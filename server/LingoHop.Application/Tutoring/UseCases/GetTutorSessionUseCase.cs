using LingoHop.Application.Abstractions;
using LingoHop.Application.Common;
using LingoHop.Application.Tutoring.Dtos;
using LingoHop.Domain.Tutoring;

namespace LingoHop.Application.Tutoring.UseCases;

/// <summary>One of the learner's conversations with what was said. Anyone else's does not exist for them.</summary>
public sealed class GetTutorSessionUseCase(ICurrentLearner currentLearner, ITutorSessionRepository sessions)
{
    public async Task<Result<TutorSessionDto>> ExecuteAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        var learner = await currentLearner.GetAsync(cancellationToken);
        var session = await sessions.FindByIdAsync(sessionId, cancellationToken);

        return session is null || !session.IsOwnedBy(learner.Id)
            ? TutorErrors.NotFound(sessionId)
            : session.ToDto();
    }
}

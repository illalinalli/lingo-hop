using LingoHop.Application.Abstractions;
using LingoHop.Application.Common;
using LingoHop.Application.Tutoring.Dtos;
using LingoHop.Domain.Tutoring;

namespace LingoHop.Application.Tutoring.UseCases;

/// <summary>The learner's latest conversations with the tutor, most recently used first.</summary>
public sealed class ListTutorSessionsUseCase(ICurrentLearner currentLearner, ITutorSessionRepository sessions)
{
    private const int MaxListed = 50;

    public async Task<Result<IReadOnlyList<TutorSessionSummaryDto>>> ExecuteAsync(
        CancellationToken cancellationToken = default)
    {
        var learner = await currentLearner.GetAsync(cancellationToken);
        var conversations = await sessions.ListByOwnerAsync(learner.Id, MaxListed, cancellationToken);

        return Result.Success<IReadOnlyList<TutorSessionSummaryDto>>([.. conversations.Select(conversation => conversation.ToSummaryDto())]);
    }
}

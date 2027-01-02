using LingoHop.Application.Abstractions;
using LingoHop.Application.Abstractions.Speech;
using LingoHop.Application.Abstractions.Tutoring;
using LingoHop.Application.Common;
using LingoHop.Application.Tutoring.Dtos;
using LingoHop.Domain.Tutoring;

namespace LingoHop.Application.Tutoring.UseCases;

/// <summary>Whether the learner can talk to the tutor right now, and how much longer today.</summary>
public sealed class GetTutorStatusUseCase(
    ICurrentLearner currentLearner,
    ITutorModel model,
    ISpeechRecognizer recognizer,
    ISpeechSynthesizer synthesizer,
    ITutorUsage usage,
    ITutorAccess access,
    IClock clock)
{
    public async Task<Result<TutorStatusDto>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var learner = await currentLearner.GetAsync(cancellationToken);
        var remaining = await usage.GetRemainingAsync(learner.Id, clock.Today, cancellationToken);

        return new TutorStatusDto
        {
            IsAvailable = model.IsAvailable && recognizer.IsAvailable && synthesizer.IsAvailable
                && access.IsAllowed(learner),
            HasTestParts = model.IsFake || recognizer.IsFake,
            DailyLimitSeconds = (int)usage.LearnerDailyLimit.TotalSeconds,
            RemainingTodaySeconds = (int)remaining.TotalSeconds,
            Topics = Enum.GetNames<TutorTopic>(),
        };
    }
}

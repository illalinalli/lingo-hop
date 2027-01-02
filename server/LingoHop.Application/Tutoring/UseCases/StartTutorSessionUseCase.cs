using LingoHop.Application.Abstractions;
using LingoHop.Application.Common;
using LingoHop.Application.Tutoring.Dtos;
using LingoHop.Domain.Tutoring;

namespace LingoHop.Application.Tutoring.UseCases;

/// <param name="Topic">One of the <see cref="TutorTopic"/> names.</param>
public sealed record StartTutorSessionCommand(string Topic);

/// <summary>Creates an empty conversation. The tutor opens it once the learner connects to talk. Uses no talking time.</summary>
public sealed class StartTutorSessionUseCase(
    ICurrentLearner currentLearner,
    ITutorSessionRepository sessions,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public async Task<Result<TutorSessionDto>> ExecuteAsync(
        StartTutorSessionCommand command,
        CancellationToken cancellationToken = default)
    {
        var name = Enum.GetNames<TutorTopic>()
            .FirstOrDefault(topic => topic.Equals(command.Topic, StringComparison.OrdinalIgnoreCase));
        if (name is null)
        {
            return TutorErrors.UnknownTopic();
        }

        var learner = await currentLearner.GetAsync(cancellationToken);
        var topic = Enum.Parse<TutorTopic>(name);

        var session = TutorSession.Start(learner.Id, topic, clock.UtcNow);
        sessions.Add(session);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return session.ToDto();
    }
}

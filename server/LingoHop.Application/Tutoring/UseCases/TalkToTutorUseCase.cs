using LingoHop.Application.Abstractions;
using LingoHop.Application.Abstractions.Speech;
using LingoHop.Application.Abstractions.Tutoring;
using LingoHop.Application.Common;
using LingoHop.Application.Tutoring.Talking;
using LingoHop.Domain.Tutoring;
using Microsoft.Extensions.Logging;

namespace LingoHop.Application.Tutoring.UseCases;

/// <summary>
/// Talks with the tutor by voice, in one of the learner's conversations, until they stop, leave
/// or run out of time. Audio is passed through and never kept; what was said is saved as text.
/// </summary>
public sealed class TalkToTutorUseCase(
    ICurrentLearner currentLearner,
    ITutorSessionRepository sessions,
    TutorDialogue dialogue,
    ITutorModel model,
    ITutorUsage usage,
    ITutorAccess access,
    ISpeechRecognizer recognizer,
    ISpeechSynthesizer synthesizer,
    ActiveTutorTalks talks,
    IClock clock,
    ILogger<TalkToTutorUseCase> logger)
{
    /// <param name="sessionId">The conversation.</param>
    /// <param name="input">Microphone audio and playback reports, until the learner stops.</param>
    /// <param name="listener">Receives what is heard, said and spoken.</param>
    /// <param name="cancellationToken">The learner went away. What was already said is still saved.</param>
    public async Task<Result> ExecuteAsync(
        Guid sessionId,
        IAsyncEnumerable<TutorTalkInput> input,
        ITutorTalkListener listener,
        CancellationToken cancellationToken = default)
    {
        if (!model.IsAvailable || !recognizer.IsAvailable || !synthesizer.IsAvailable)
        {
            return Result.Failure(TutorErrors.Unavailable());
        }

        var learner = await currentLearner.GetAsync(cancellationToken);

        if (!access.IsAllowed(learner))
        {
            return Result.Failure(TutorErrors.NotOpenYet());
        }

        // Claimed before the conversation is read, so nobody else changes it from here on.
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

            if (session.IsFull)
            {
                return Result.Failure(TutorErrors.ConversationFull());
            }

            return await new TutorTalk(
                    session, learner, dialogue, usage, recognizer, synthesizer, listener, clock, logger)
                .RunAsync(input, cancellationToken);
        }
        finally
        {
            talks.Release(learner.Id);
        }
    }
}

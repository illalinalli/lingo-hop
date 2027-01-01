using LingoHop.Application.Common;
using LingoHop.Domain.Tutoring;

namespace LingoHop.Application.Tutoring;

/// <summary>Failures the tutor use cases can return, in one place.</summary>
public static class TutorErrors
{
    public static Error NotFound(Guid sessionId) =>
        Error.NotFound("tutor.not_found", $"Tutor conversation {sessionId} was not found.");

    public static Error UnknownTopic() =>
        Error.Validation("tutor.topic", $"Pick one of: {string.Join(", ", Enum.GetNames<TutorTopic>())}.");

    public static Error Unavailable() =>
        Error.Unavailable("tutor.unavailable", "The tutor is not set up on this server.");

    public static Error NotOpenYet() =>
        Error.Forbidden("tutor.not_open", "The tutor is not open to everyone yet.");

    public static Error AlreadyTalking() =>
        Error.Conflict("tutor.already_talking", "You are already talking to the tutor. End that first, or wait a moment.");

    public static Error ConversationFull() =>
        Error.Conflict("tutor.full", "This conversation is full. Start a new one.");

    public static Error SpeechFailed() =>
        Error.Unavailable("tutor.speech_failed", "The tutor cannot hear you right now. Try again in a moment.");

    public static Error LearnerLimitReached(TimeSpan limit) =>
        Error.Conflict("tutor.daily_limit", $"You talked for {limit.TotalMinutes:0} minutes today. Come back tomorrow!");

    public static Error AppLimitReached() =>
        Error.Conflict("tutor.app_limit", "The tutor is resting. Come back tomorrow!");
}

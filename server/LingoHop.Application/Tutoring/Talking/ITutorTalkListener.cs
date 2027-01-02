using LingoHop.Application.Tutoring.Dtos;

namespace LingoHop.Application.Tutoring.Talking;

/// <summary>What the learner's side is told while they talk with the tutor. Never throws.</summary>
public interface ITutorTalkListener
{
    /// <param name="phase">What the tutor is doing now.</param>
    /// <param name="reply">The answer being thought about or spoken; the last one while listening.</param>
    Task PhaseAsync(TutorTalkPhase phase, int reply);

    /// <summary>The learner's turn as recognised so far.</summary>
    Task HearingAsync(string text);

    /// <summary>A turn of either side was saved.</summary>
    Task TurnAsync(TutorTurnDto turn);

    /// <summary>A sentence of the answer begins; the audio that follows belongs to it.</summary>
    Task SentenceAsync(int reply, string text);

    /// <summary>The next audio of the answer, to be played after what came before.</summary>
    Task AudioAsync(int reply, byte[] audio);

    /// <summary>The answer has no more audio: report back when all of it was played.</summary>
    Task ReplyEndedAsync(int reply);

    /// <summary>The learner spoke: stop playing at once and report how far it got.</summary>
    Task InterruptedAsync(int reply);

    Task CorrectionsAsync(Guid turnId, IReadOnlyList<TutorCorrectionDto> corrections);

    /// <summary>Talking time left today.</summary>
    Task TimeLeftAsync(int seconds);

    /// <summary>Something went wrong that the conversation survives.</summary>
    Task NoticeAsync(string message);
}

public enum TutorTalkPhase
{
    Listening,
    Thinking,
    Speaking,
}

/// <summary>What the learner's side sends: microphone audio, and how far an answer was played.</summary>
public abstract record TutorTalkInput;

/// <summary>A chunk in <see cref="Abstractions.Speech.SpeechInputFormat"/>.</summary>
public sealed record TutorTalkAudio(byte[] Chunk) : TutorTalkInput;

/// <param name="Reply">The answer it is about.</param>
/// <param name="PlayedMs">How much of its audio has really been heard.</param>
/// <param name="IsOver">
/// Nothing more of it will be played: it came to its end, or the learner stopped it. Before the
/// end, this interrupts the tutor.
/// </param>
public sealed record TutorTalkPlayback(int Reply, double PlayedMs, bool IsOver) : TutorTalkInput;

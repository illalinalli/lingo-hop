using LingoHop.Domain.Tutoring;
using LingoHop.Domain.Users;

namespace LingoHop.Application.Abstractions.Tutoring;

/// <summary>
/// The AI that decides what the tutor says. Text in, text out: it knows nothing about audio, and
/// it is the only place that knows which provider answers. Answering and correcting are
/// separate, so the spoken answer never waits for the corrections.
/// </summary>
public interface ITutorModel
{
    /// <summary>Whether the model is set up on this server (for example, has an API key).</summary>
    bool IsAvailable { get; }

    /// <summary>Stands in for a real model, which the learner is told.</summary>
    bool IsFake { get; }

    /// <summary>
    /// Answers the learner, piece by piece as it is written, so the first sentence can be spoken
    /// before the last one exists. Stop reading, or cancel, to interrupt it.
    /// </summary>
    /// <exception cref="TutorFailedException">The model could not answer, or broke off.</exception>
    IAsyncEnumerable<TutorReplyPart> ReplyAsync(
        TutorModelRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Finds the mistakes in the last turn of the request, the most useful first.</summary>
    /// <exception cref="TutorFailedException">The model could not give a usable answer.</exception>
    Task<TutorModelCorrections> FindCorrectionsAsync(
        TutorModelRequest request,
        CancellationToken cancellationToken = default);
}

/// <param name="Level">The level to speak at.</param>
/// <param name="Topic">What the conversation is about.</param>
/// <param name="Turns">The latest turns, oldest first. The last one is the learner's.</param>
public sealed record TutorModelRequest(
    EnglishLevel Level,
    TutorTopic Topic,
    IReadOnlyList<TutorModelTurn> Turns);

/// <param name="Speaker">Who said it.</param>
/// <param name="Text">What was said, as far as it was heard.</param>
/// <param name="WasInterrupted">The learner spoke over the rest of it.</param>
public sealed record TutorModelTurn(TutorSpeaker Speaker, string Text, bool WasInterrupted);

/// <summary>Something that arrives while the model answers.</summary>
public abstract record TutorReplyPart;

/// <summary>The next piece of the answer; not necessarily a whole word.</summary>
public sealed record TutorReplyText(string Text) : TutorReplyPart;

/// <summary>Tokens billed since the previous report. May arrive more than once.</summary>
public sealed record TutorReplyTokens(TutorTokens Tokens) : TutorReplyPart;

public sealed record TutorModelCorrections(IReadOnlyList<TutorModelCorrection> Items, TutorTokens Tokens);

public sealed record TutorModelCorrection(
    string Original,
    string Corrected,
    string Explanation,
    string? ExplanationRussian);

/// <summary>Tokens as the provider bills them.</summary>
public readonly record struct TutorTokens(int Input, int Output)
{
    public static TutorTokens operator +(TutorTokens left, TutorTokens right) =>
        new(left.Input + right.Input, left.Output + right.Output);
}

/// <summary>The tutor model did not give a usable answer. The learner can simply speak again.</summary>
public sealed class TutorFailedException(string message, Exception? innerException = null)
    : Exception(message, innerException);

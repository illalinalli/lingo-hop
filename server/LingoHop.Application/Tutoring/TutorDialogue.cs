using System.Runtime.CompilerServices;
using LingoHop.Application.Abstractions;
using LingoHop.Application.Abstractions.Tutoring;
using LingoHop.Domain.Tutoring;
using LingoHop.Domain.Users;

namespace LingoHop.Application.Tutoring;

/// <summary>
/// The steps of a conversation with the tutor, in text: the learner was heard, the tutor answers,
/// the answer was spoken, the learner is corrected. Whoever drives the audio calls them; nothing
/// here knows about microphones or speech services.
/// <para>
/// What touches the conversation must be called one at a time. Reading an answer and waiting for
/// corrections touch nothing and may run beside it.
/// </para>
/// </summary>
public sealed class TutorDialogue(
    ITutorModel model,
    ITutorUsage usage,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    /// <summary>Turns the model sees. Older ones are left out, which keeps long conversations cheap and quick.</summary>
    public const int HistoryLength = 20;

    /// <summary>Saves what the learner said, before anything can go wrong with the answer.</summary>
    public async Task<TutorTurn> HeardAsync(
        TutorSession session,
        string text,
        CancellationToken cancellationToken = default)
    {
        var turn = session.AddLearnerTurn(Shorten(text), clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return turn;
    }

    /// <summary>
    /// The tutor's answer, piece by piece. Nothing of it is saved: pass what was really spoken to
    /// <see cref="SpokenAsync"/>. Stop reading to interrupt the tutor.
    /// </summary>
    /// <exception cref="TutorFailedException">The model could not answer, or broke off.</exception>
    public IAsyncEnumerable<string> AnswerAsync(
        TutorSession session,
        User learner,
        CancellationToken cancellationToken = default) =>
        // The request is built here and not on first read, which may happen on another thread.
        ReadAnswerAsync(RequestFor(session, learner), learner, cancellationToken);

    private async IAsyncEnumerable<string> ReadAnswerAsync(
        TutorModelRequest request,
        User learner,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var tokens = default(TutorTokens);
        try
        {
            await foreach (var part in model.ReplyAsync(request, cancellationToken))
            {
                switch (part)
                {
                    case TutorReplyText { Text.Length: > 0 } piece:
                        yield return piece.Text;
                        break;

                    case TutorReplyTokens billed:
                        tokens += billed.Tokens;
                        break;
                }
            }
        }
        finally
        {
            // An interrupted answer is billed too, and the learner may be gone by now.
            await RecordAsync(learner, tokens);
        }
    }

    /// <summary>Saves what the learner heard of the answer; <c>null</c> when they heard none of it.</summary>
    public async Task<TutorTurn?> SpokenAsync(
        TutorSession session,
        string heard,
        bool wasInterrupted,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(heard))
        {
            return null;
        }

        var turn = session.AddTutorTurn(Shorten(heard), wasInterrupted, clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return turn;
    }

    /// <summary>
    /// Looks for mistakes in the learner's last turn; <c>null</c> when the model failed, which
    /// must not disturb the conversation.
    /// </summary>
    public async Task<TutorModelCorrections?> FindCorrectionsAsync(
        TutorSession session,
        User learner,
        CancellationToken cancellationToken = default)
    {
        // Built before the first await, so turns added meanwhile are not in it.
        var request = RequestFor(session, learner);
        try
        {
            return await model.FindCorrectionsAsync(request, cancellationToken);
        }
        catch (TutorFailedException)
        {
            return null;
        }
    }

    /// <summary>Saves the usable corrections of one learner turn.</summary>
    public async Task<IReadOnlyList<TutorCorrection>> CorrectAsync(
        TutorSession session,
        User learner,
        Guid turnId,
        TutorModelCorrections found,
        CancellationToken cancellationToken = default)
    {
        await RecordAsync(learner, found.Tokens);

        var corrections = Usable(found.Items);
        if (corrections.Count > 0)
        {
            session.Correct(turnId, corrections);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return corrections;
    }

    private static TutorModelRequest RequestFor(TutorSession session, User learner) => new(
        learner.EnglishLevel,
        session.Topic,
        [
            .. session.Transcript
                .TakeLast(HistoryLength)
                .Select(turn => new TutorModelTurn(turn.Speaker, turn.Text, turn.WasInterrupted)),
        ]);

    private Task RecordAsync(User learner, TutorTokens tokens) =>
        tokens == default
            ? Task.CompletedTask
            : usage.RecordTokensAsync(learner.Id, clock.Today, tokens, CancellationToken.None);

    /// <summary>A model can return anything: one odd correction must not cost the learner the others.</summary>
    private static List<TutorCorrection> Usable(IEnumerable<TutorModelCorrection> found) =>
    [
        .. found
            .Where(correction => IsUsable(correction.Original)
                                 && IsUsable(correction.Corrected)
                                 && IsUsable(correction.Explanation)
                                 && correction.Original.Trim() != correction.Corrected.Trim())
            .Take(TutorSession.MaxCorrections)
            .Select(correction => new TutorCorrection(
                correction.Original,
                correction.Corrected,
                correction.Explanation,
                IsUsable(correction.ExplanationRussian) ? correction.ExplanationRussian : null)),
    ];

    private static bool IsUsable(string? text) =>
        !string.IsNullOrWhiteSpace(text) && text.Length <= TutorCorrection.MaxTextLength;

    private static string Shorten(string text) =>
        text.Length <= TutorSession.MaxTurnLength ? text : text[..TutorSession.MaxTurnLength];
}

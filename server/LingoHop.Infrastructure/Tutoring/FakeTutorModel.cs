using System.Runtime.CompilerServices;
using LingoHop.Application.Abstractions.Tutoring;
using Microsoft.Extensions.Options;

namespace LingoHop.Infrastructure.Tutoring;

/// <summary>
/// Stands in for the real model in development, where it costs nothing. Repeats back what it
/// heard, word by word like a real model, and corrects one well-known mistake. Saying "please
/// fail" makes it fail, to try out how that is handled.
/// </summary>
internal sealed class FakeTutorModel(IOptions<TutorOptions> options) : ITutorModel
{
    /// <summary>Roughly how a real model feels: a moment of thought, then a stream of words.</summary>
    private static readonly TimeSpan ThinkingTime = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan WordTime = TimeSpan.FromMilliseconds(30);

    public bool IsAvailable => options.Value.UseFake;

    public bool IsFake => true;

    public async IAsyncEnumerable<TutorReplyPart> ReplyAsync(
        TutorModelRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var text = Hear(request);
        await Task.Delay(ThinkingTime, cancellationToken);
        foreach (var word in $"You said: {text} Can you tell me more?".Split(' '))
        {
            yield return new TutorReplyText(word + " ");
            await Task.Delay(WordTime, cancellationToken);
        }
    }

    public Task<TutorModelCorrections> FindCorrectionsAsync(
        TutorModelRequest request,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<TutorModelCorrection> corrections =
            Hear(request).Contains("I goed", StringComparison.OrdinalIgnoreCase)
                ?
                [
                    new TutorModelCorrection(
                        "I goed",
                        "I went",
                        "\"Go\" is irregular. The past form is \"went\".",
                        "Глагол \"go\" неправильный. Прошедшая форма - \"went\"."),
                ]
                : [];

        return Task.FromResult(new TutorModelCorrections(corrections, default));
    }

    private static string Hear(TutorModelRequest request)
    {
        var text = request.Turns[^1].Text;
        return text.Contains("please fail", StringComparison.OrdinalIgnoreCase)
            ? throw new TutorFailedException("The fake tutor was asked to fail.")
            : text;
    }
}

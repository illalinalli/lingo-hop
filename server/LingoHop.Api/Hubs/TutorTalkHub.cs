using System.Runtime.CompilerServices;
using LingoHop.Application.Tutoring.Dtos;
using LingoHop.Application.Tutoring.Talking;
using LingoHop.Application.Tutoring.UseCases;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace LingoHop.Api.Hubs;

/// <summary>What the server sends a client of <see cref="TutorTalkHub"/>; see <see cref="ITutorTalkListener"/>.</summary>
public interface ITutorTalkClient
{
    /// <param name="phase"><c>Listening</c>, <c>Thinking</c> or <c>Speaking</c>.</param>
    /// <param name="reply">The number of the answer.</param>
    Task Phase(string phase, int reply);

    Task Hearing(string text);

    Task Turn(TutorTurnDto turn);

    Task Sentence(int reply, string text);

    /// <summary>Base64 audio: 24 kHz, 16-bit little-endian PCM, mono.</summary>
    Task Audio(int reply, byte[] audio);

    Task ReplyEnded(int reply);

    Task Interrupted(int reply);

    Task Corrections(Guid turnId, IReadOnlyList<TutorCorrectionDto> corrections);

    Task TimeLeft(int seconds);

    Task Notice(string message);
}

/// <summary>
/// One item of the client's stream: either <see cref="Audio"/>, or how far an answer was played.
/// One stream for both keeps them in order.
/// </summary>
public sealed record TutorTalkMessage
{
    /// <summary>Base64 microphone audio: 16 kHz, 16-bit little-endian PCM, mono, about 80 ms.</summary>
    public byte[]? Audio { get; init; }

    /// <summary>The answer that <see cref="PlayedMs"/> is about.</summary>
    public int Reply { get; init; }

    public double PlayedMs { get; init; }

    /// <summary>Nothing more of the answer will be played. Before its end, this interrupts the tutor.</summary>
    public bool IsOver { get; init; }
}

/// <summary>
/// Talking with the tutor by voice. Connect to <c>/hubs/tutor</c> and invoke <c>Talk</c> with one
/// of the caller's conversations and a stream of <see cref="TutorTalkMessage"/>. Completing the
/// stream ends the conversation; the invocation returns once the last words are saved, with
/// what the learner should know when the conversation ended for another reason.
/// Authenticated like <see cref="LiveConversationHub"/>.
/// </summary>
[Authorize]
public sealed class TutorTalkHub(TalkToTutorUseCase talk, ILogger<TutorTalkHub> logger) : Hub<ITutorTalkClient>
{
    public const string Path = "/hubs/tutor";

    /// <returns>
    /// Why the conversation ended or never began, for the learner; <c>null</c> when they ended it.
    /// Not an exception: running out of time is normal, and SignalR logs every exception as an error.
    /// </returns>
    public async Task<string?> Talk(Guid sessionId, IAsyncEnumerable<TutorTalkMessage> input)
    {
        var result = await talk.ExecuteAsync(
            sessionId,
            ReadAsync(input, Context.ConnectionAborted),
            new CallerListener(Clients.Caller, logger),
            Context.ConnectionAborted);

        if (result.IsSuccess)
        {
            return null;
        }

        logger.LogInformation("A tutor conversation ended with {Code}", result.Error.Code);
        return result.Error.Message;
    }

    private static async IAsyncEnumerable<TutorTalkInput> ReadAsync(
        IAsyncEnumerable<TutorTalkMessage> input,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var message in input.WithCancellation(cancellationToken))
        {
            yield return message.Audio is { } audio
                ? new TutorTalkAudio(audio)
                : new TutorTalkPlayback(message.Reply, message.PlayedMs, message.IsOver);
        }
    }

    /// <summary>Forwards to the caller; a caller that has gone away is not an error.</summary>
    private sealed class CallerListener(ITutorTalkClient caller, ILogger logger) : ITutorTalkListener
    {
        public Task PhaseAsync(TutorTalkPhase phase, int reply) =>
            SendAsync(() => caller.Phase(phase.ToString(), reply));

        public Task HearingAsync(string text) => SendAsync(() => caller.Hearing(text));

        public Task TurnAsync(TutorTurnDto turn) => SendAsync(() => caller.Turn(turn));

        public Task SentenceAsync(int reply, string text) => SendAsync(() => caller.Sentence(reply, text));

        public Task AudioAsync(int reply, byte[] audio) => SendAsync(() => caller.Audio(reply, audio));

        public Task ReplyEndedAsync(int reply) => SendAsync(() => caller.ReplyEnded(reply));

        public Task InterruptedAsync(int reply) => SendAsync(() => caller.Interrupted(reply));

        public Task CorrectionsAsync(Guid turnId, IReadOnlyList<TutorCorrectionDto> corrections) =>
            SendAsync(() => caller.Corrections(turnId, corrections));

        public Task TimeLeftAsync(int seconds) => SendAsync(() => caller.TimeLeft(seconds));

        public Task NoticeAsync(string message) => SendAsync(() => caller.Notice(message));

        private async Task SendAsync(Func<Task> send)
        {
            try
            {
                await send();
            }
            catch (Exception exception)
            {
                logger.LogDebug(exception, "Could not pass a part of a tutor conversation on to its caller");
            }
        }
    }
}

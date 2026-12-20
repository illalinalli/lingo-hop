using LingoHop.Application.Conversations;
using LingoHop.Application.Conversations.Dtos;
using LingoHop.Application.Conversations.UseCases;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace LingoHop.Api.Hubs;

/// <summary>What the server sends a client of <see cref="LiveConversationHub"/>.</summary>
public interface ILiveConversationClient
{
    /// <summary>The utterance in progress changed; replaces the previous interim line.</summary>
    Task Interim(LiveInterimDto interim);

    /// <summary>An utterance was finished and saved to the transcript.</summary>
    Task Final(LiveUtteranceDto utterance);
}

/// <summary>
/// Live transcription of a conversation. Connect to <c>/hubs/live-conversation?sessionId=…</c> -
/// participants of that conversation only - then invoke <c>Transcribe</c> with a stream of
/// base64 audio chunks: 16 kHz, 16-bit little-endian PCM, mono, about 100 ms each. Interim and
/// final lines come back as <c>Interim</c> and <c>Final</c>. Completing the stream stops
/// transcription; the invocation returns once the last words are saved.
/// <para>
/// Browsers cannot set headers on a WebSocket, so the Telegram <c>initData</c> goes in the
/// <c>access_token</c> query parameter (the SignalR client's <c>accessTokenFactory</c>).
/// </para>
/// </summary>
[Authorize]
public sealed class LiveConversationHub(
    CheckLiveConversationAccessUseCase checkAccess,
    TranscribeConversationLiveUseCase transcribeLive,
    ILogger<LiveConversationHub> logger) : Hub<ILiveConversationClient>
{
    public const string Path = "/hubs/live-conversation";

    private const string SessionIdQuery = "sessionId";
    private const string SessionIdItem = "lingohop:session-id";

    public override async Task OnConnectedAsync()
    {
        var rawSessionId = Context.GetHttpContext()?.Request.Query[SessionIdQuery].ToString();
        if (!Guid.TryParse(rawSessionId, out var sessionId))
        {
            throw new HubException($"Connect with ?{SessionIdQuery}=<conversation id>.");
        }

        var access = await checkAccess.ExecuteAsync(sessionId, Context.ConnectionAborted);
        if (!access.IsSuccess)
        {
            // Closes the connection; the client sees this message.
            throw new HubException(access.Error.Message);
        }

        Context.Items[SessionIdItem] = sessionId;
        await base.OnConnectedAsync();
    }

    /// <summary>Transcribes the audio streamed in until the client completes the stream.</summary>
    /// <param name="audio">Base64 chunks of 16 kHz 16-bit mono PCM.</param>
    public async Task Transcribe(IAsyncEnumerable<byte[]> audio)
    {
        var sessionId = (Guid)Context.Items[SessionIdItem]!;

        var result = await transcribeLive.ExecuteAsync(
            sessionId,
            audio,
            new CallerListener(Clients.Caller, logger),
            Context.ConnectionAborted);

        if (!result.IsSuccess)
        {
            throw new HubException(result.Error.Message);
        }
    }

    /// <summary>Forwards to the caller; a caller that has gone away is not an error.</summary>
    private sealed class CallerListener(ILiveConversationClient caller, ILogger logger) : ILiveTranscriptListener
    {
        public Task InterimAsync(LiveInterimDto interim) => SendAsync(() => caller.Interim(interim));

        public Task FinalAsync(LiveUtteranceDto utterance) => SendAsync(() => caller.Final(utterance));

        private async Task SendAsync(Func<Task> send)
        {
            try
            {
                await send();
            }
            catch (Exception exception)
            {
                logger.LogDebug(exception, "Could not pass a live transcript line on to its caller");
            }
        }
    }
}

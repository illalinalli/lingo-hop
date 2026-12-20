using System.Net.WebSockets;
using LingoHop.Application.Abstractions.Transcription;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LingoHop.Infrastructure.Transcription;

/// <summary>
/// Live transcription with Deepgram's streaming API: a WebSocket that takes raw PCM and answers
/// with interim and final results, diarized so every word carries a speaker number.
/// See https://developers.deepgram.com/reference/speech-to-text/listen-streaming.
/// </summary>
internal sealed class DeepgramLiveTranscriptionService(
    IOptions<DeepgramOptions> options,
    ILoggerFactory loggerFactory) : ILiveTranscriptionService
{
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);

    private readonly DeepgramOptions _options = options.Value;
    private readonly ILogger _logger = loggerFactory.CreateLogger<DeepgramLiveTranscriptionService>();

    public bool IsAvailable => _options.HasApiKey;

    public async Task<ILiveTranscriptionStream> OpenAsync(CancellationToken cancellationToken = default)
    {
        if (!IsAvailable)
        {
            throw new TranscriptionFailedException("Deepgram is not configured: Deepgram:ApiKey is empty.");
        }

        var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("Authorization", $"Token {_options.ApiKey}");
        socket.Options.CollectHttpResponseDetails = true;

        using var connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        connectTimeout.CancelAfter(ConnectTimeout);

        var uri = ListenUri();
        try
        {
            await socket.ConnectAsync(uri, connectTimeout.Token);
        }
        catch (WebSocketException exception)
        {
            // A refused key or a bad parameter comes back as the handshake's HTTP status.
            _logger.LogWarning(
                exception,
                "Deepgram refused a live stream ({Query}) with HTTP {StatusCode}",
                uri.Query,
                (int)socket.HttpStatusCode);
            socket.Dispose();
            throw new TranscriptionFailedException("Deepgram refused the live stream.", exception);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            socket.Dispose();
            throw new TranscriptionFailedException("Deepgram did not open the live stream in time.", exception);
        }
        catch
        {
            socket.Dispose();
            throw;
        }

        return new DeepgramLiveStream(socket, loggerFactory.CreateLogger<DeepgramLiveStream>());
    }

    private Uri ListenUri()
    {
        var builder = new UriBuilder(new Uri(new Uri(_options.BaseUrl), "v1/listen"))
        {
            Query = $"model={Uri.EscapeDataString(_options.Model)}" +
                    "&language=en&diarize=true&interim_results=true&utterance_end_ms=1000" +
                    "&punctuate=true&smart_format=true" +
                    $"&encoding=linear16&sample_rate={LiveAudioFormat.SampleRate}&channels={LiveAudioFormat.Channels}",
        };

        // Same host as the REST API; https:443 becomes wss:443.
        builder.Scheme = builder.Scheme == Uri.UriSchemeHttp ? "ws" : "wss";
        return builder.Uri;
    }
}

using System.Globalization;
using System.Net.WebSockets;
using LingoHop.Application.Abstractions.Speech;
using LingoHop.Infrastructure.Transcription;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LingoHop.Infrastructure.Speech.Deepgram;

/// <summary>
/// Listens with Deepgram Flux, which is made for conversations: it says itself when somebody
/// starts to speak and when they have finished, from what is said and not only from the silence.
/// See https://developers.deepgram.com/reference/speech-to-text/listen-flux.
/// </summary>
internal sealed class DeepgramSpeechRecognizer(
    IOptions<DeepgramOptions> account,
    IOptions<DeepgramListeningOptions> options,
    ILogger<DeepgramSpeechRecognizer> logger) : ISpeechRecognizer
{
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Deepgram hangs up after 60 seconds without audio or a ping.</summary>
    private static readonly TimeSpan PingInterval = TimeSpan.FromSeconds(20);

    private readonly DeepgramOptions _account = account.Value;
    private readonly DeepgramListeningOptions _options = options.Value;

    public bool IsAvailable => _options.Enabled && _account.HasApiKey;

    public bool IsFake => false;

    public async Task<ISpeechRecognition> OpenAsync(CancellationToken cancellationToken = default)
    {
        if (!IsAvailable)
        {
            throw new SpeechFailedException("Listening with Deepgram is off, or Deepgram:ApiKey is empty.");
        }

        var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("Authorization", $"Token {_account.ApiKey}");
        socket.Options.CollectHttpResponseDetails = true;
        socket.Options.KeepAliveInterval = PingInterval;

        // With a timeout .NET sends real pings, which Deepgram asks for, and notices a dead line.
        socket.Options.KeepAliveTimeout = PingInterval;

        using var connecting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        connecting.CancelAfter(ConnectTimeout);

        try
        {
            await socket.ConnectAsync(ListenUri(), connecting.Token);
        }
        catch (WebSocketException exception)
        {
            // A refused key or a wrong setting comes back as the HTTP status.
            logger.LogWarning(
                exception, "Deepgram refused to listen, with HTTP {StatusCode}", (int)socket.HttpStatusCode);
            socket.Dispose();
            throw new SpeechFailedException("Deepgram refused to listen.", exception);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            socket.Dispose();
            throw new SpeechFailedException("Deepgram did not answer in time.", exception);
        }
        catch
        {
            socket.Dispose();
            throw;
        }

        return new DeepgramRecognition(socket, logger);
    }

    internal Uri ListenUri()
    {
        var confidence = _options.EndOfTurnConfidence.ToString(CultureInfo.InvariantCulture);
        var builder = new UriBuilder(new Uri(new Uri(_account.BaseUrl), "v2/listen"))
        {
            Query = $"model={Uri.EscapeDataString(_options.Model)}" +
                    $"&encoding=linear16&sample_rate={SpeechInputFormat.SampleRate}" +
                    $"&eot_threshold={confidence}&eot_timeout_ms={_options.EndOfTurnSilenceMs}" +
                    (_options.AllowTraining ? "" : "&mip_opt_out=true"),
        };

        // Same host as the REST API; https:443 becomes wss:443.
        builder.Scheme = builder.Scheme == Uri.UriSchemeHttp ? "ws" : "wss";
        return builder.Uri;
    }
}

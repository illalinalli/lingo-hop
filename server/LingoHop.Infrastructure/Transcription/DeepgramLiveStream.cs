using System.Buffers;
using System.Net.WebSockets;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using LingoHop.Application.Abstractions.Transcription;
using Microsoft.Extensions.Logging;

namespace LingoHop.Infrastructure.Transcription;

/// <summary>
/// One open Deepgram streaming connection. Audio is sent as binary frames; Deepgram answers
/// with JSON text frames. When the audio is over, <c>CloseStream</c> asks Deepgram to finish
/// the last words and close the socket, which ends <see cref="ReadEventsAsync"/>.
/// </summary>
internal sealed class DeepgramLiveStream : ILiveTranscriptionStream
{
    /// <summary>Deepgram closes a stream that has had no data for 10 seconds; stay well under.</summary>
    private static readonly TimeSpan KeepAliveInterval = TimeSpan.FromSeconds(4);

    /// <summary>How long to wait, once the audio is over, for Deepgram to send the last words.</summary>
    private static readonly TimeSpan FinishTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Larger messages than this are not something Deepgram sends; refuse them.</summary>
    private const int MaxMessageBytes = 1024 * 1024;

    private static readonly byte[] KeepAliveMessage = Encoding.UTF8.GetBytes("""{"type":"KeepAlive"}""");
    private static readonly byte[] CloseStreamMessage = Encoding.UTF8.GetBytes("""{"type":"CloseStream"}""");

    private readonly ClientWebSocket _socket;
    private readonly ILogger _logger;

    // ClientWebSocket allows one send at a time; audio and keep-alives come from different tasks.
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    // Stops the keep-alives on disposal, and the reading once the finish timeout passes.
    private readonly CancellationTokenSource _lifetime = new();
    private readonly Task _keepAlive;

    private long _lastSentAt = Environment.TickCount64;
    private int _completed;

    public DeepgramLiveStream(ClientWebSocket socket, ILogger logger)
    {
        _socket = socket;
        _logger = logger;
        _keepAlive = KeepAliveAsync();
    }

    private bool IsCompleted => Volatile.Read(ref _completed) == 1;

    public Task SendAudioAsync(ReadOnlyMemory<byte> audio, CancellationToken cancellationToken = default) =>
        IsCompleted
            ? Task.CompletedTask
            : SendAsync(audio, WebSocketMessageType.Binary, cancellationToken);

    public async Task CompleteAsync()
    {
        if (Interlocked.Exchange(ref _completed, 1) == 1)
        {
            return;
        }

        _lifetime.CancelAfter(FinishTimeout);
        try
        {
            await SendAsync(CloseStreamMessage, WebSocketMessageType.Text, _lifetime.Token);
        }
        catch (Exception exception) when (exception is TranscriptionFailedException or OperationCanceledException)
        {
            // The socket is already gone; reading reports how it ended.
        }
    }

    public async IAsyncEnumerable<LiveTranscriptEvent> ReadEventsAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        using var reading = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);
        var assembler = new DeepgramUtteranceAssembler();
        var buffer = new ArrayBufferWriter<byte>(16 * 1024);

        while (true)
        {
            buffer.ResetWrittenCount();
            var outcome = await ReceiveAsync(buffer, reading.Token);

            if (outcome == ReceiveOutcome.Message)
            {
                foreach (var recognised in Interpret(buffer.WrittenMemory, assembler))
                {
                    yield return recognised;
                }

                continue;
            }

            // Closed or broken: the words finalised so far still become an utterance.
            foreach (var recognised in assembler.Finish())
            {
                yield return recognised;
            }

            if (outcome == ReceiveOutcome.Broken)
            {
                throw new TranscriptionFailedException("Deepgram's live stream broke.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            yield break;
        }
    }

    public async ValueTask DisposeAsync()
    {
        Interlocked.Exchange(ref _completed, 1);
        await _lifetime.CancelAsync();
        await _keepAlive;

        if (_socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
        {
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                await _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, timeout.Token);
            }
            catch (Exception exception) when (exception is WebSocketException or OperationCanceledException)
            {
                // Nothing more to say to a socket that is already gone.
            }
        }

        _socket.Dispose();
        _lifetime.Dispose();
        _sendLock.Dispose();
    }

    private async Task SendAsync(
        ReadOnlyMemory<byte> data,
        WebSocketMessageType type,
        CancellationToken cancellationToken)
    {
        await _sendLock.WaitAsync(cancellationToken);
        try
        {
            await _socket.SendAsync(data, type, endOfMessage: true, cancellationToken);
            Volatile.Write(ref _lastSentAt, Environment.TickCount64);
        }
        catch (Exception exception) when (exception is WebSocketException or InvalidOperationException)
        {
            // InvalidOperationException: the socket is no longer open.
            throw new TranscriptionFailedException("Deepgram's live stream broke.", exception);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    /// <summary>
    /// Sends <c>KeepAlive</c> whenever no audio went out for a while - the microphone may be
    /// slow to start, or the phone's connection may stall - so Deepgram does not hang up.
    /// </summary>
    private async Task KeepAliveAsync()
    {
        try
        {
            while (!IsCompleted)
            {
                await Task.Delay(KeepAliveInterval, _lifetime.Token);
                var idleMs = Environment.TickCount64 - Volatile.Read(ref _lastSentAt);
                if (!IsCompleted && idleMs >= KeepAliveInterval.TotalMilliseconds)
                {
                    await SendAsync(KeepAliveMessage, WebSocketMessageType.Text, _lifetime.Token);
                }
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or TranscriptionFailedException)
        {
            // Disposed, or the socket broke - reading reports that.
        }
    }

    private async Task<ReceiveOutcome> ReceiveAsync(ArrayBufferWriter<byte> buffer, CancellationToken cancellationToken)
    {
        try
        {
            while (true)
            {
                var result = await _socket.ReceiveAsync(buffer.GetMemory(4096), cancellationToken);

                if (result.MessageType == WebSocketMessageType.Close)
                {
                    return HandleClose();
                }

                buffer.Advance(result.Count);
                if (buffer.WrittenCount > MaxMessageBytes)
                {
                    _logger.LogWarning("Deepgram sent a live message larger than {MaxBytes} bytes", MaxMessageBytes);
                    return ReceiveOutcome.Broken;
                }

                if (result.EndOfMessage)
                {
                    if (result.MessageType == WebSocketMessageType.Text)
                    {
                        return ReceiveOutcome.Message;
                    }

                    // Deepgram only sends text; skip anything else.
                    buffer.ResetWrittenCount();
                }
            }
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested && IsCompleted)
        {
            _logger.LogWarning(
                "Deepgram did not finish a live stream within {Timeout} of its end; the last words may be missing",
                FinishTimeout);
            return ReceiveOutcome.Closed;
        }
        catch (OperationCanceledException)
        {
            // The caller gave up on reading.
            return ReceiveOutcome.Closed;
        }
        catch (WebSocketException exception)
        {
            _logger.LogWarning(exception, "Deepgram's live stream broke");
            return ReceiveOutcome.Broken;
        }
    }

    private ReceiveOutcome HandleClose()
    {
        if (_socket.CloseStatus is WebSocketCloseStatus.NormalClosure)
        {
            return ReceiveOutcome.Closed;
        }

        // Deepgram explains itself in the close reason, e.g. "NET-0001" when audio stopped coming.
        _logger.LogWarning(
            "Deepgram closed a live stream with {CloseStatus}: {Reason}",
            (int?)_socket.CloseStatus,
            _socket.CloseStatusDescription);
        return ReceiveOutcome.Broken;
    }

    private IReadOnlyList<LiveTranscriptEvent> Interpret(ReadOnlyMemory<byte> json, DeepgramUtteranceAssembler assembler)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var type = root.TryGetProperty("type", out var typeElement) ? typeElement.GetString() : null;

            switch (type)
            {
                case "Results":
                    var results = root.Deserialize<DeepgramLiveResults>();
                    var words = results?.Channel?.Alternatives?.FirstOrDefault()?.Words ?? [];
                    return assembler.OnResults(words, results?.IsFinal == true, results?.SpeechFinal == true);

                case "UtteranceEnd":
                    return assembler.OnUtteranceEnd();

                case "Metadata":
                    _logger.LogInformation(
                        "Deepgram live stream {RequestId} finished",
                        root.TryGetProperty("request_id", out var requestId) ? requestId.GetString() : null);
                    return [];

                case "SpeechStarted":
                    return [];

                default:
                    // Errors and warnings, or something newer than this adapter.
                    _logger.LogWarning("Deepgram sent a live message of type {Type}: {Message}", type, Truncate(root.GetRawText(), 500));
                    return [];
            }
        }
        catch (JsonException exception)
        {
            _logger.LogWarning(exception, "Deepgram sent a live message that could not be read");
            return [];
        }
    }

    private static string Truncate(string text, int maxLength) =>
        text.Length <= maxLength ? text : text[..maxLength] + "…";

    private enum ReceiveOutcome
    {
        Message,
        Closed,
        Broken,
    }

    // Only the parts of a Results message this adapter reads.
    private sealed record DeepgramLiveResults(
        [property: JsonPropertyName("is_final")] bool? IsFinal,
        [property: JsonPropertyName("speech_final")] bool? SpeechFinal,
        [property: JsonPropertyName("channel")] DeepgramLiveChannel? Channel);

    private sealed record DeepgramLiveChannel(
        [property: JsonPropertyName("alternatives")] IReadOnlyList<DeepgramLiveAlternative>? Alternatives);

    private sealed record DeepgramLiveAlternative(
        [property: JsonPropertyName("words")] IReadOnlyList<DeepgramLiveWord>? Words);
}

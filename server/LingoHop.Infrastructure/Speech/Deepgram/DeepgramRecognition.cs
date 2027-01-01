using System.Buffers;
using System.Net.WebSockets;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using LingoHop.Application.Abstractions.Speech;
using Microsoft.Extensions.Logging;

namespace LingoHop.Infrastructure.Speech.Deepgram;

/// <summary>
/// One open Flux connection: audio goes out as binary frames, and <c>TurnInfo</c> comes back as
/// JSON. <c>CloseStream</c> makes Deepgram finish what it already has and hang up.
/// </summary>
internal sealed class DeepgramRecognition(ClientWebSocket socket, ILogger logger) : ISpeechRecognition
{
    /// <summary>How long Deepgram may take for the last words once the audio is over.</summary>
    private static readonly TimeSpan FinishTimeout = TimeSpan.FromSeconds(4);

    private const int MaxMessageBytes = 1024 * 1024;

    // A socket takes one message at a time; audio and the end come from different tasks.
    private readonly SemaphoreSlim _sending = new(1);

    // Ends the reading when Deepgram does not hang up in time.
    private readonly CancellationTokenSource _finishing = new();

    private volatile bool _isComplete;

    public async Task SendAudioAsync(ReadOnlyMemory<byte> audio, CancellationToken cancellationToken = default)
    {
        await _sending.WaitAsync(cancellationToken);
        try
        {
            if (!_isComplete)
            {
                // The caller cannot cancel this half-way: that would break the connection, and lose
                // the last words with it.
                await socket.SendAsync(audio, WebSocketMessageType.Binary, endOfMessage: true, _finishing.Token);
            }
        }
        catch (Exception exception) when (IsBroken(exception))
        {
            throw new SpeechFailedException("The connection to Deepgram broke.", exception);
        }
        finally
        {
            _sending.Release();
        }
    }

    public async Task CompleteAsync()
    {
        if (_isComplete)
        {
            return;
        }

        try
        {
            _finishing.CancelAfter(FinishTimeout);
            await _sending.WaitAsync(_finishing.Token);
            try
            {
                if (!_isComplete)
                {
                    _isComplete = true;
                    await socket.SendAsync(
                        """{"type":"CloseStream"}"""u8.ToArray(),
                        WebSocketMessageType.Text,
                        endOfMessage: true,
                        _finishing.Token);
                }
            }
            finally
            {
                _sending.Release();
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException || IsBroken(exception))
        {
            // Already gone; reading tells how it ended.
            _isComplete = true;
        }
    }

    public async IAsyncEnumerable<SpeechHeard> ReadEventsAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        using var reading = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _finishing.Token);
        var turns = new DeepgramTurns();
        var buffer = new ArrayBufferWriter<byte>(16 * 1024);

        while (await ReceiveAsync(buffer, reading.Token))
        {
            var message = Read(buffer.WrittenSpan);
            if (message?.Type == "Error")
            {
                break;
            }

            if (message?.Type == "TurnInfo")
            {
                foreach (var heard in turns.On(message.Event, message.Transcript))
                {
                    yield return heard;
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();

        foreach (var heard in turns.Finish())
        {
            yield return heard;
        }

        // Hanging up is only right after we asked for it.
        if (!_isComplete)
        {
            throw new SpeechFailedException("Deepgram stopped listening.");
        }
    }

    public ValueTask DisposeAsync()
    {
        // Nobody reads any more, so there is nothing to wait for. Dropping the connection also
        // makes sure that Deepgram stops counting.
        _isComplete = true;
        socket.Abort();
        socket.Dispose();
        _finishing.Dispose();
        return ValueTask.CompletedTask;
    }

    /// <summary>One whole text message into the buffer; false when there are no more.</summary>
    private async Task<bool> ReceiveAsync(ArrayBufferWriter<byte> buffer, CancellationToken cancellationToken)
    {
        buffer.ResetWrittenCount();
        try
        {
            while (true)
            {
                var received = await socket.ReceiveAsync(buffer.GetMemory(4096), cancellationToken);
                if (received.MessageType == WebSocketMessageType.Close)
                {
                    if (!_isComplete)
                    {
                        logger.LogWarning(
                            "Deepgram hung up with {CloseStatus}: {Reason}",
                            (int?)socket.CloseStatus,
                            socket.CloseStatusDescription);
                    }

                    return false;
                }

                buffer.Advance(received.Count);
                if (buffer.WrittenCount > MaxMessageBytes)
                {
                    logger.LogWarning("Deepgram sent a message larger than {MaxBytes} bytes", MaxMessageBytes);
                    return false;
                }

                if (received.EndOfMessage)
                {
                    return true;
                }
            }
        }
        catch (OperationCanceledException)
        {
            if (_finishing.IsCancellationRequested)
            {
                logger.LogWarning("Deepgram did not finish in time; the last words may be missing");
            }

            return false;
        }
        catch (Exception exception) when (IsBroken(exception))
        {
            if (!_isComplete)
            {
                logger.LogWarning(exception, "The connection to Deepgram broke");
            }

            return false;
        }
    }

    private FluxMessage? Read(ReadOnlySpan<byte> json)
    {
        try
        {
            var message = JsonSerializer.Deserialize<FluxMessage>(json);
            switch (message?.Type)
            {
                case "Connected":
                    logger.LogInformation("Deepgram is listening, request {RequestId}", message.RequestId);
                    break;

                case "Error" or "Warning":
                    logger.LogWarning(
                        "Deepgram sent {Type} {Code}: {Description}", message.Type, message.Code, message.Description);
                    break;
            }

            return message;
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "Deepgram sent a message that could not be read");
            return null;
        }
    }

    /// <summary>The socket is closed, aborted or disposed.</summary>
    private static bool IsBroken(Exception exception) =>
        exception is WebSocketException or InvalidOperationException;

    // Only the parts of the messages this adapter reads.
    private sealed record FluxMessage(
        [property: JsonPropertyName("type")] string? Type,
        [property: JsonPropertyName("event")] string? Event,
        [property: JsonPropertyName("transcript")] string? Transcript,
        [property: JsonPropertyName("request_id")] string? RequestId,
        [property: JsonPropertyName("code")] string? Code,
        [property: JsonPropertyName("description")] string? Description);
}

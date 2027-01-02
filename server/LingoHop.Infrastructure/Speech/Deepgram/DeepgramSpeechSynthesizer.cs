using System.Globalization;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using LingoHop.Application.Abstractions.Speech;
using LingoHop.Infrastructure.Transcription;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LingoHop.Infrastructure.Speech.Deepgram;

/// <summary>
/// Speaks with Deepgram Aura, for servers too small for Kokoro. One request per sentence; the
/// audio is passed on while Deepgram still makes the rest of it.
/// See https://developers.deepgram.com/reference/text-to-speech/speak-request.
/// </summary>
internal sealed class DeepgramSpeechSynthesizer(
    IHttpClientFactory http,
    IOptions<DeepgramOptions> account,
    IOptions<DeepgramVoiceOptions> options,
    IOptions<DeepgramListeningOptions> listening,
    ILogger<DeepgramSpeechSynthesizer> logger) : ISpeechSynthesizer
{
    /// <summary>100 ms of audio.</summary>
    private const int ChunkBytes = SpeechOutputFormat.SampleRate / 10 * sizeof(short);

    private readonly DeepgramOptions _account = account.Value;
    private readonly DeepgramVoiceOptions _options = options.Value;

    /// <summary>The longest wait for an answer, and then for each next piece of it.</summary>
    public TimeSpan Patience { get; init; } = TimeSpan.FromSeconds(10);

    public bool IsAvailable => _options.Enabled && _account.HasApiKey;

    public async IAsyncEnumerable<byte[]> SpeakAsync(
        string sentence,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (!IsAvailable)
        {
            throw new SpeechFailedException("Speaking with Deepgram is off, or Deepgram:ApiKey is empty.");
        }

        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var response = await GuardAsync(() => AskAsync(sentence, waiting.Token), waiting, cancellationToken);
        await using var audio = await response.Content.ReadAsStreamAsync(cancellationToken);

        var buffer = new byte[ChunkBytes];
        var filled = 0;
        while (true)
        {
            var read = await GuardAsync(
                () => audio.ReadAsync(buffer.AsMemory(filled), waiting.Token).AsTask(), waiting, cancellationToken);
            if (read == 0)
            {
                yield break;
            }

            // The network may cut a sample in two; its first byte waits for the second.
            filled += read;
            var whole = filled - filled % sizeof(short);
            if (whole > 0)
            {
                yield return buffer[..whole];
                buffer[0] = buffer[filled - 1];
                filled -= whole;
            }
        }
    }

    internal Uri SpeakUri() => new(
        new Uri(_account.BaseUrl),
        $"v1/speak?model={Uri.EscapeDataString(_options.Model)}" +
        $"&encoding=linear16&sample_rate={SpeechOutputFormat.SampleRate}&container=none" +
        $"&speed={_options.Speed.ToString(CultureInfo.InvariantCulture)}" +
        (listening.Value.AllowTraining ? "" : "&mip_opt_out=true"));

    private async Task<HttpResponseMessage> AskAsync(string sentence, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, SpeakUri());
        request.Headers.TryAddWithoutValidation("Authorization", $"Token {_account.ApiKey}");
        request.Content = JsonContent.Create(new { text = sentence });

        var response = await http.CreateClient(nameof(DeepgramSpeechSynthesizer))
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            // What Deepgram charges for; the words themselves do not belong in a log.
            logger.LogInformation("Deepgram speaks {Characters} characters", sentence.Length);
            return response;
        }

        logger.LogWarning("Deepgram refused to speak, with HTTP {StatusCode}", (int)response.StatusCode);
        response.Dispose();
        throw new SpeechFailedException("Deepgram refused to speak.");
    }

    private async Task<T> GuardAsync<T>(
        Func<Task<T>> step, CancellationTokenSource waiting, CancellationToken cancellationToken)
    {
        waiting.CancelAfter(Patience);
        try
        {
            return await step();
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new SpeechFailedException("Deepgram did not answer in time.", exception);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            logger.LogWarning(exception, "The connection to Deepgram's voice broke");
            throw new SpeechFailedException("The connection to Deepgram's voice broke.", exception);
        }
        finally
        {
            // The listener may take its time between two pieces.
            waiting.CancelAfter(Timeout.InfiniteTimeSpan);
        }
    }
}

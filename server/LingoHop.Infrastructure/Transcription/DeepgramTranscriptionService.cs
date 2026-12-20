using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using LingoHop.Application.Abstractions.Transcription;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LingoHop.Infrastructure.Transcription;

/// <summary>
/// Transcribes recordings with Deepgram's pre-recorded API, with diarization on so the
/// transcript comes back split by speaker. The audio is streamed straight through; nothing
/// is written to disk or kept.
/// See https://developers.deepgram.com/reference/speech-to-text/listen-pre-recorded.
/// </summary>
internal sealed class DeepgramTranscriptionService(
    HttpClient http,
    IOptions<DeepgramOptions> options,
    ILogger<DeepgramTranscriptionService> logger) : ITranscriptionService
{
    private readonly DeepgramOptions _options = options.Value;

    public bool IsAvailable => _options.HasApiKey;

    public async Task<IReadOnlyList<TranscribedUtterance>> TranscribeAsync(
        Stream audio,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        if (!IsAvailable)
        {
            throw new TranscriptionFailedException("Deepgram is not configured: Deepgram:ApiKey is empty.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, ListenPath());
        request.Headers.Authorization = new AuthenticationHeaderValue("Token", _options.ApiKey);
        request.Content = new StreamContent(audio);
        request.Content.Headers.ContentType = MediaTypeHeaderValue.TryParse(contentType, out var mediaType)
            ? mediaType
            : new MediaTypeHeaderValue("application/octet-stream");

        DeepgramResponse? body;
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                // Deepgram's error body explains what it disliked (format, key, quota) - log it,
                // but never pass it on to the learner.
                var detail = await response.Content.ReadAsStringAsync(cancellationToken);
                logger.LogWarning(
                    "Deepgram refused a transcription with {StatusCode}: {Detail}",
                    (int)response.StatusCode,
                    Truncate(detail, 500));
                throw new TranscriptionFailedException($"Deepgram answered {(int)response.StatusCode}.");
            }

            body = await response.Content.ReadFromJsonAsync<DeepgramResponse>(cancellationToken);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            // HttpClient.Timeout surfaces as a cancellation nobody asked for.
            throw new TranscriptionFailedException("Deepgram did not answer in time.", exception);
        }
        catch (HttpRequestException exception)
        {
            throw new TranscriptionFailedException("Deepgram could not be reached.", exception);
        }
        catch (JsonException exception)
        {
            throw new TranscriptionFailedException("Deepgram's answer could not be read.", exception);
        }

        var utterances = body?.Results?.Utterances
                         ?? throw new TranscriptionFailedException("Deepgram's answer had no utterances.");

        return
        [
            .. utterances
                .Where(utterance => !string.IsNullOrWhiteSpace(utterance.Transcript))
                .Select(utterance => new TranscribedUtterance(
                    utterance.Speaker ?? 0,
                    utterance.Transcript!.Trim(),
                    ToMilliseconds(utterance.Start),
                    Math.Max(ToMilliseconds(utterance.Start), ToMilliseconds(utterance.End)))),
        ];
    }

    private string ListenPath() =>
        $"v1/listen?model={Uri.EscapeDataString(_options.Model)}" +
        "&language=en&diarize=true&utterances=true&punctuate=true&smart_format=true";

    private static int ToMilliseconds(double seconds) =>
        (int)Math.Clamp(Math.Round(seconds * 1000), 0, int.MaxValue);

    private static string Truncate(string text, int maxLength) =>
        text.Length <= maxLength ? text : text[..maxLength] + "…";

    // Only the parts of Deepgram's answer this adapter reads.
    private sealed record DeepgramResponse(
        [property: JsonPropertyName("results")] DeepgramResults? Results);

    private sealed record DeepgramResults(
        [property: JsonPropertyName("utterances")] IReadOnlyList<DeepgramUtterance>? Utterances);

    private sealed record DeepgramUtterance(
        [property: JsonPropertyName("start")] double Start,
        [property: JsonPropertyName("end")] double End,
        [property: JsonPropertyName("transcript")] string? Transcript,
        [property: JsonPropertyName("speaker")] int? Speaker);
}

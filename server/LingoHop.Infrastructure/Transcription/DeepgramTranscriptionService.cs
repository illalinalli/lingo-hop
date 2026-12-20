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

        LogSpeakers(request.RequestUri, body);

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

    private string ListenPath()
    {
        var path = $"v1/listen?model={Uri.EscapeDataString(_options.Model)}" +
            "&language=en&diarize=true&utterances=true&punctuate=true&smart_format=true";
        return string.IsNullOrWhiteSpace(_options.DiarizeVersion)
            ? path
            : $"{path}&diarize_version={Uri.EscapeDataString(_options.DiarizeVersion)}";
    }

    /// <summary>
    /// Logs the speaker numbers Deepgram returned - never the words - so a transcript that comes
    /// back with a single speaker can be told apart from a parsing mistake.
    /// </summary>
    private void LogSpeakers(Uri? requestUri, DeepgramResponse body)
    {
        var utterances = body.Results?.Utterances ?? [];
        var words = body.Results?.Channels?.FirstOrDefault()?.Alternatives?.FirstOrDefault()?.Words ?? [];

        logger.LogInformation(
            "Deepgram diarization for request {RequestId} ({Query}): utterance speakers [{UtteranceSpeakers}]; " +
            "word speakers {WordSpeakers} over {WordCount} words; utterances mixing speakers: {MixedUtterances}",
            body.Metadata?.RequestId,
            requestUri?.Query,
            string.Join(",", utterances.Select(u => u.Speaker?.ToString() ?? "null")),
            Histogram(words.Select(word => word.Speaker)),
            words.Count,
            utterances.Count(u => (u.Words ?? []).Select(word => word.Speaker).Distinct().Count() > 1));
    }

    private static string Histogram(IEnumerable<int?> speakers) =>
        "{" + string.Join(
            ", ",
            speakers
                .GroupBy(speaker => speaker)
                .OrderBy(group => group.Key ?? -1)
                .Select(group => $"{group.Key?.ToString() ?? "null"}: {group.Count()}")) + "}";

    private static int ToMilliseconds(double seconds) =>
        (int)Math.Clamp(Math.Round(seconds * 1000), 0, int.MaxValue);

    private static string Truncate(string text, int maxLength) =>
        text.Length <= maxLength ? text : text[..maxLength] + "…";

    // Only the parts of Deepgram's answer this adapter reads.
    private sealed record DeepgramResponse(
        [property: JsonPropertyName("metadata")] DeepgramMetadata? Metadata,
        [property: JsonPropertyName("results")] DeepgramResults? Results);

    private sealed record DeepgramMetadata(
        [property: JsonPropertyName("request_id")] string? RequestId);

    private sealed record DeepgramResults(
        [property: JsonPropertyName("channels")] IReadOnlyList<DeepgramChannel>? Channels,
        [property: JsonPropertyName("utterances")] IReadOnlyList<DeepgramUtterance>? Utterances);

    private sealed record DeepgramChannel(
        [property: JsonPropertyName("alternatives")] IReadOnlyList<DeepgramAlternative>? Alternatives);

    private sealed record DeepgramAlternative(
        [property: JsonPropertyName("words")] IReadOnlyList<DeepgramWord>? Words);

    private sealed record DeepgramUtterance(
        [property: JsonPropertyName("start")] double Start,
        [property: JsonPropertyName("end")] double End,
        [property: JsonPropertyName("transcript")] string? Transcript,
        [property: JsonPropertyName("speaker")] int? Speaker,
        [property: JsonPropertyName("words")] IReadOnlyList<DeepgramWord>? Words);

    private sealed record DeepgramWord(
        [property: JsonPropertyName("word")] string? Word,
        [property: JsonPropertyName("punctuated_word")] string? PunctuatedWord,
        [property: JsonPropertyName("start")] double Start,
        [property: JsonPropertyName("end")] double End,
        [property: JsonPropertyName("speaker")] int? Speaker);
}

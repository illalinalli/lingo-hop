using System.Net;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Helpers;
using Anthropic.Models.Messages;
using LingoHop.Application.Abstractions.Tutoring;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LingoHop.Infrastructure.Tutoring.Claude;

/// <summary>
/// The tutor's mind, by Claude (https://platform.claude.com/docs). Two requests for every learner
/// turn: the answer, as quick as possible because someone is waiting for it, and the corrections,
/// with time to think.
/// </summary>
internal sealed partial class ClaudeTutorModel : ITutorModel, IDisposable
{
    /// <summary>A safety net. The rules ask for a few sentences, which are far shorter.</summary>
    private const int MaxReplyTokens = 500;

    /// <summary>Thinking counts too, so this is much more than the corrections themselves need.</summary>
    private const int MaxCorrectionTokens = 4000;

    /// <summary>Said instead of an answer when Claude declines one.</summary>
    internal const string Declined = "Sorry, I can't talk about that. Let's talk about something else.";

    /// <summary>Room for "um, sorry, I mean" between a mistake and the learner's own correction.</summary>
    private const int MaxWordsBeforeFix = 5;

    private static readonly TimeSpan ReplyTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan CorrectionTimeout = TimeSpan.FromSeconds(30);

    private readonly ClaudeOptions _options;
    private readonly ILogger<ClaudeTutorModel> _logger;
    private readonly AnthropicClient _client;
    private readonly IAnthropicClient _correcting;

    public ClaudeTutorModel(IOptions<ClaudeOptions> options, ILogger<ClaudeTutorModel> logger)
    {
        _options = options.Value;
        _logger = logger;

        // All set here, so that no other Anthropic account configured on this computer is used.
        _client = new AnthropicClient
        {
            ApiKey = _options.ApiKey,
            AuthToken = null,
            BaseUrl = _options.BaseUrl,
            Timeout = ReplyTimeout,
            StreamIdleTimeout = ReplyTimeout,
            MaxRetries = 1,
        };
        _correcting = _client.WithOptions(client => client with { Timeout = CorrectionTimeout });
    }

    public bool IsAvailable => _options.Enabled && _options.HasApiKey;

    public bool IsFake => false;

    public async IAsyncEnumerable<TutorReplyPart> ReplyAsync(
        TutorModelRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        EnsureAvailable();

        var stream = _client.Messages.CreateStreaming(
            new MessageCreateParams
            {
                Model = _options.Model,
                MaxTokens = MaxReplyTokens,
                System = ClaudePrompts.ReplyRules(request.Level, request.Topic),
                Messages = ClaudePrompts.Conversation(request.Turns),

                // Small talk needs no thinking, and every moment of it is silence for the learner.
                Thinking = new ThinkingConfigDisabled(),
                OutputConfig = new OutputConfig { Effort = Effort.Low },
            },
            cancellationToken);

        var hasText = false;
        var reportedOutput = 0;
        string? stopReason = null;

        await using var events = stream.GetAsyncEnumerator(cancellationToken);
        while (await TryAsync(async () => await events.MoveNextAsync(), cancellationToken))
        {
            var current = events.Current;
            if (current.TryPickStart(out var start))
            {
                yield return Tokens(InputOf(start.Message.Usage), 0);
            }
            else if (current.TryPickContentBlockDelta(out var block) && block.Delta.TryPickText(out var text))
            {
                // The real number only comes at the end, which an interrupted answer never
                // reaches. Until then it is estimated, at about four characters a token.
                var estimate = (text.Text.Length + 3) / 4;
                reportedOutput += estimate;
                yield return Tokens(0, estimate);

                hasText |= !string.IsNullOrWhiteSpace(text.Text);
                yield return new TutorReplyText(text.Text);
            }
            else if (current.TryPickDelta(out var end))
            {
                stopReason = end.Delta.StopReason?.Raw() ?? stopReason;
                var output = (int)end.Usage.OutputTokens;
                yield return Tokens(0, output - reportedOutput);
                reportedOutput = output;
            }
        }

        if (stopReason == "refusal")
        {
            _logger.LogInformation("Claude declined to answer a learner.");
            yield return new TutorReplyText(hasText ? " " + Declined : Declined);
        }
        else if (!hasText || stopReason is null)
        {
            _logger.LogWarning("Claude's answer was empty or broke off; stop reason {StopReason}", stopReason);
            throw new TutorFailedException("Claude gave no complete answer.");
        }
    }

    public async Task<TutorModelCorrections> FindCorrectionsAsync(
        TutorModelRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureAvailable();

        // "Yes." and "Pizza!" cannot be wrong enough to pay for.
        if (!request.Turns[^1].Text.Trim().Contains(' '))
        {
            return new TutorModelCorrections([], default);
        }

        var message = await TryAsync(
            () => _correcting.Messages.Create(
                new MessageCreateParams
                {
                    Model = _options.Model,
                    MaxTokens = MaxCorrectionTokens,
                    System = ClaudePrompts.CorrectionRules(request.Level),
                    Messages = ClaudePrompts.ToCorrect(request.Turns),
                    Thinking = new ThinkingConfigAdaptive(),
                    OutputConfig = new OutputConfig
                    {
                        Effort = Effort.Medium,
                        Format = StructuredOutput.CreateJsonFormat<Findings>(),
                    },
                },
                cancellationToken),
            cancellationToken);

        var tokens = new TutorTokens(InputOf(message.Usage), (int)message.Usage.OutputTokens);
        return new TutorModelCorrections(Read(message, request.Turns[^1].Text), tokens);
    }

    public void Dispose() => _client.Dispose();

    /// <summary>Nothing usable is no corrections, not an error: what it cost must still be counted.</summary>
    private IReadOnlyList<TutorModelCorrection> Read(Message message, string said)
    {
        var stopReason = message.StopReason?.Raw();
        var json = message.Content.Select(block => block.Value).OfType<TextBlock>().LastOrDefault()?.Text;
        if (stopReason != "end_turn" || json is null)
        {
            _logger.LogWarning("Claude gave no corrections; stop reason {StopReason}", stopReason);
            return [];
        }

        try
        {
            return
            [
                .. (StructuredOutput.Parse<Findings>(json)?.Mistakes ?? [])
                    .Where(mistake => IsReal(mistake, said) && !IsFixedByLearner(mistake, said))
                    .Select(mistake => new TutorModelCorrection(
                        mistake.Original,
                        mistake.Corrected,
                        mistake.Explanation,
                        IsReadable(mistake.ExplanationRussian) ? mistake.ExplanationRussian : null)),
            ];
        }
        catch (Exception exception) when (exception is JsonException or AnthropicException)
        {
            _logger.LogWarning("Claude's corrections could not be read: {Error}", exception.GetType().Name);
            return [];
        }
    }

    /// <summary>
    /// Only something the learner really said, and not a comma or a capital letter, which the
    /// speech recognition put there.
    /// </summary>
    private static bool IsReal(Mistake mistake, string said)
    {
        var original = Words(mistake.Original);
        return original.Trim().Length > 0
               && original != Words(mistake.Corrected)
               && Words(said).Contains(original, StringComparison.Ordinal);
    }

    /// <summary>
    /// Claude sometimes writes a word half in Cyrillic and half in Latin letters, or stops in the
    /// middle: a quotation mark inside the text also ends it. Such an explanation is left out; the
    /// English one is still there.
    /// </summary>
    private static bool IsReadable(string? russian) =>
        russian is not null && SentenceEnd().IsMatch(russian) && !MixedLetters().IsMatch(russian);

    [GeneratedRegex(@"[.!?…][»”""')]*\s*$")]
    private static partial Regex SentenceEnd();

    [GeneratedRegex(@"\p{IsCyrillic}[A-Za-z\u00C0-\u024F]|[A-Za-z\u00C0-\u024F]\p{IsCyrillic}")]
    private static partial Regex MixedLetters();

    /// <summary>
    /// "I goed, sorry, I went": the right words follow soon after the wrong ones. Claude is told to
    /// leave these alone, but often does not. Only soon after, because the same words much later
    /// have another reason.
    /// </summary>
    private static bool IsFixedByLearner(Mistake mistake, string said)
    {
        var words = Words(said);
        var original = Words(mistake.Original);
        var end = words.IndexOf(original, StringComparison.Ordinal) + original.Length - 1;
        var corrected = words.IndexOf(Words(mistake.Corrected), end, StringComparison.Ordinal);
        return corrected >= 0 && words[end..corrected].Count(character => character == ' ') <= MaxWordsBeforeFix;
    }

    /// <summary>The words alone, between single spaces: <c>" i dont know "</c>.</summary>
    private static string Words(string? text)
    {
        var words = (text ?? "").ToLowerInvariant()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(word => string.Concat(word.Where(char.IsLetterOrDigit)))
            .Where(word => word.Length > 0);
        return $" {string.Join(' ', words)} ";
    }

    private void EnsureAvailable()
    {
        if (!IsAvailable)
        {
            throw new TutorFailedException("Claude is off, or Tutor:Claude:ApiKey is empty.");
        }
    }

    /// <summary>Turns every way Claude can fail into the one the tutor knows.</summary>
    private async Task<T> TryAsync<T>(Func<Task<T>> call, CancellationToken cancellationToken)
    {
        try
        {
            return await call();
        }
        catch (AnthropicApiException exception)
        {
            // Claude's own explanation, such as a refused key or no credit left. It repeats neither
            // the key nor the conversation.
            _logger.LogWarning(
                "Claude refused, with HTTP {StatusCode}: {Message}", (int)exception.StatusCode, exception.Message);
            throw new TutorFailedException("Claude refused the request.", exception);
        }
        catch (Exception exception) when (
            exception is AnthropicException or HttpRequestException or IOException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            _logger.LogWarning("Claude could not be reached or broke off: {Error}", exception.GetType().Name);
            throw new TutorFailedException("Claude could not be reached or broke off.", exception);
        }
    }

    private static TutorReplyTokens Tokens(int input, int output) => new(new TutorTokens(input, output));

    private static int InputOf(Usage usage) =>
        (int)(usage.InputTokens + (usage.CacheCreationInputTokens ?? 0) + (usage.CacheReadInputTokens ?? 0));

    /// <summary>The shape Claude has to answer in.</summary>
    internal sealed class Findings
    {
        public List<Mistake> Mistakes { get; set; } = [];
    }

    internal sealed class Mistake
    {
        public string Original { get; set; } = "";

        public string Corrected { get; set; } = "";

        public string Explanation { get; set; } = "";

        public string ExplanationRussian { get; set; } = "";
    }
}

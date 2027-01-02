using System.Collections.Concurrent;
using System.Text.Json;
using LingoHop.Application.Abstractions.Tutoring;
using LingoHop.Domain.Tutoring;
using LingoHop.Domain.Users;
using LingoHop.Infrastructure;
using LingoHop.Infrastructure.Tutoring;
using LingoHop.Infrastructure.Tutoring.Claude;
using LingoHop.Tests.Evaluation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace LingoHop.Tests.Infrastructure;

/// <summary>Against a stand-in on this computer; nothing here ever reaches Claude.</summary>
public sealed class ClaudeTutorModelTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_answer_arrives_piece_by_piece_with_what_it_cost()
    {
        await using var claude = await FakeClaude.StartAsync(async server =>
        {
            await server.BeginAsync(inputTokens: 120);
            await server.TextAsync("Nice! ");
            await server.TextAsync("Which one do you like?");
            await server.EndAsync("end_turn", outputTokens: 11);
        });

        var parts = await ReadAsync(claude.Model(), Request("I like soup"));

        Assert.Equal(["Nice! ", "Which one do you like?"], Texts(parts));
        Assert.Equal(new TutorTokens(120, 11), Cost(parts));
    }

    [Fact]
    public async Task The_answer_request_is_quick_and_has_the_whole_conversation()
    {
        await using var claude = await FakeClaude.StartAsync(async server =>
        {
            await server.BeginAsync(1);
            await server.TextAsync("Ok.");
            await server.EndAsync("end_turn", 1);
        });

        await ReadAsync(claude.Model(), new TutorModelRequest(
            EnglishLevel.A2,
            TutorTopic.Food,
            [
                new TutorModelTurn(TutorSpeaker.Tutor, "Hi! What do you", WasInterrupted: true),
                new TutorModelTurn(TutorSpeaker.Learner, "I like soup", WasInterrupted: false),
            ]));

        Assert.Equal("Bearer test-key", claude.Authorization);
        Assert.Equal("/v1/messages", claude.Path);
        var body = claude.Requests.Single();
        Assert.Equal("claude-haiku-5-5", body.GetProperty("model").GetString());
        Assert.Equal("disabled", body.GetProperty("thinking").GetProperty("type").GetString());
        Assert.Equal("low", body.GetProperty("output_config").GetProperty("effort").GetString());
        Assert.Contains("level is A2", body.GetProperty("system").GetString());
        Assert.Contains("topic is food", body.GetProperty("system").GetString());

        // Settings this model answers with an error.
        Assert.False(body.TryGetProperty("temperature", out _));
        Assert.False(body.TryGetProperty("fallbacks", out _));

        Assert.Equal(
            [
                ("user", "(The learner joins the conversation.)"),
                ("assistant", "Hi! What do you"),
                ("user", "(The learner spoke before you had finished.) I like soup"),
            ],
            body.GetProperty("messages").EnumerateArray().Select(message =>
                (message.GetProperty("role").GetString(), message.GetProperty("content").GetString())));
    }

    [Fact]
    public async Task An_interrupted_answer_stops_the_request_and_still_counts()
    {
        var hungUp = new TaskCompletionSource();
        await using var claude = await FakeClaude.StartAsync(async server =>
        {
            await server.BeginAsync(100);
            await server.TextAsync("Twelve chars");
            await using var _ = server.HungUp.Register(hungUp.SetResult);
            await Task.Delay(Timeout.Infinite, server.HungUp);
        });

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        List<TutorReplyPart> parts = [];
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var part in claude.Model().ReplyAsync(Request("I like soup"), stop.Token))
            {
                parts.Add(part);
                if (part is TutorReplyText)
                {
                    await stop.CancelAsync();
                }
            }
        });

        await hungUp.Task.WaitAsync(TimeSpan.FromSeconds(5), Cancellation);
        Assert.Equal(new TutorTokens(100, 3), Cost(parts));
    }

    [Theory]
    [InlineData("", ClaudeTutorModel.Declined)]
    [InlineData("Well,", "Well, " + ClaudeTutorModel.Declined)]
    public async Task When_claude_declines_the_tutor_changes_the_subject(string before, string expected)
    {
        await using var claude = await FakeClaude.StartAsync(async server =>
        {
            await server.BeginAsync(1);
            await server.TextAsync(before);
            await server.EndAsync("refusal", 1);
        });

        var parts = await ReadAsync(claude.Model(), Request("Something bad"));

        Assert.Equal(expected, string.Concat(Texts(parts)));
    }

    [Theory]
    [InlineData("empty")]
    [InlineData("breaks off")]
    [InlineData("error event")]
    public async Task An_answer_that_goes_wrong_halfway_is_a_failed_answer(string how)
    {
        await using var claude = await FakeClaude.StartAsync(async server =>
        {
            await server.BeginAsync(1);
            switch (how)
            {
                case "empty":
                    await server.EndAsync("end_turn", 1);
                    break;

                case "breaks off":
                    await server.TextAsync("I was going to");
                    server.BreakOff();
                    break;

                default:
                    await server.EventAsync(
                        "error", """{"type":"error","error":{"type":"overloaded_error","message":"Overloaded"}}""");
                    break;
            }
        });

        await Assert.ThrowsAsync<TutorFailedException>(() => ReadAsync(claude.Model(), Request("Hello there")));
    }

    [Theory]
    [InlineData(401)]
    [InlineData(400)]
    public async Task A_refused_request_fails_at_once_and_does_not_show_the_key(int status)
    {
        await using var claude = await FakeClaude.StartAsync(server => server.RefuseAsync(status));
        var log = new ListLogger();
        var model = claude.Model(log);

        var reply = await Assert.ThrowsAsync<TutorFailedException>(() => ReadAsync(model, Request("Hello there")));
        await Assert.ThrowsAsync<TutorFailedException>(
            () => model.FindCorrectionsAsync(Request("Hello there"), Cancellation));

        Assert.Equal(2, claude.Requests.Count);
        Assert.Contains($"HTTP {status}", log.Lines.First());
        Assert.DoesNotContain("test-key", reply + string.Concat(log.Lines));
        Assert.DoesNotContain("Hello there", string.Concat(log.Lines));
    }

    [Fact]
    public async Task Corrections_are_asked_for_in_a_fixed_shape()
    {
        await using var claude = await FakeClaude.StartAsync(server => server.MessageAsync(Found(("I goed", "I went"))));

        var found = await claude.Model().FindCorrectionsAsync(Request("Yesterday I goed home."), Cancellation);

        Assert.Equal([new TutorModelCorrection("I goed", "I went", "Why", "Почему.")], found.Items);
        Assert.Equal(new TutorTokens(300, 90), found.Tokens);

        var body = claude.Requests.Single();
        Assert.Equal("adaptive", body.GetProperty("thinking").GetProperty("type").GetString());
        Assert.Contains("<learner_said>Yesterday I goed home.</learner_said>", body.GetProperty("messages").ToString());
        var format = body.GetProperty("output_config").GetProperty("format");
        Assert.Equal("json_schema", format.GetProperty("type").GetString());
        var mistake = format.GetProperty("schema").GetProperty("properties").GetProperty("mistakes").GetProperty("items");
        Assert.Equal(
            ["original", "corrected", "explanation", "explanationRussian"],
            mistake.GetProperty("properties").EnumerateObject().Select(property => property.Name));
    }

    [Fact]
    public async Task Corrections_of_things_nobody_said_or_of_commas_are_left_out()
    {
        await using var claude = await FakeClaude.StartAsync(server => server.MessageAsync(Found(
            ("he goed", "he went"),
            ("dont", "don't"),
            ("go", "went"),
            ("home", "house"),
            ("I GOED, home", "I went home"))));

        var found = await claude.Model().FindCorrectionsAsync(Request("I goed home but I dont know."), Cancellation);

        Assert.Equal(["home", "I GOED, home"], found.Items.Select(item => item.Original));
    }

    [Theory]
    [InlineData("I goed, sorry, I went to school.", "I goed", "I went", false)]
    [InlineData("I goed, um, sorry, I mean, I went home.", "goed", "went", false)]
    [InlineData("I goed went home.", "goed", "went", false)]
    [InlineData("I went home and then I goed to bed.", "I goed", "I went", true)]
    [InlineData("I goed to school and after that in the evening I went home.", "I goed", "I went", true)]
    [InlineData("This film is more better than that one.", "more better", "better", true)]
    public async Task A_mistake_the_learner_fixed_at_once_is_left_out(
        string said, string original, string corrected, bool isShown)
    {
        await using var claude = await FakeClaude.StartAsync(
            server => server.MessageAsync(Found((original, corrected))));

        var found = await claude.Model().FindCorrectionsAsync(Request(said), Cancellation);

        Assert.Equal(isShown ? 1 : 0, found.Items.Count);
    }

    [Theory]
    [InlineData("После 'enjoy' нужен глагол с '-ing': I enjoy reading.", true)]
    [InlineData("После she нужно «doesn't», а не don't.", true)]
    [InlineData("После she нужно használать «doesn't».", false)]
    [InlineData("Нужно сказать «I went».", true)]
    [InlineData("Говорят: «I went.»", true)]
    [InlineData("Глагол ", false)] // Cut off where an English word in quotation marks would follow.
    [InlineData("", false)]
    [InlineData("Hужно сказать went.", false)] // The first letter is a Latin H.
    public async Task A_russian_explanation_that_is_broken_or_cut_off_is_left_out(string russian, bool isShown)
    {
        await using var claude = await FakeClaude.StartAsync(server => server.MessageAsync(
            Found(("goed", "went")).Replace(JsonSerializer.Serialize("Почему."), JsonSerializer.Serialize(russian))));

        var found = await claude.Model().FindCorrectionsAsync(Request("I goed home."), Cancellation);

        var correction = Assert.Single(found.Items);
        Assert.Equal("Why", correction.Explanation);
        Assert.Equal(isShown ? russian : null, correction.ExplanationRussian);
    }

    [Theory]
    [InlineData("end_turn", "not json")]
    [InlineData("max_tokens", """{"mistakes":[""")]
    [InlineData("refusal", null)]
    public async Task Unusable_corrections_are_none_but_their_cost_counts(string stopReason, string? text)
    {
        await using var claude = await FakeClaude.StartAsync(server => server.MessageAsync(text, stopReason));

        var found = await claude.Model().FindCorrectionsAsync(Request("I goed home."), Cancellation);

        Assert.Empty(found.Items);
        Assert.Equal(new TutorTokens(300, 90), found.Tokens);
    }

    [Fact]
    public async Task A_single_word_is_not_worth_a_request()
    {
        await using var claude = await FakeClaude.StartAsync(server => server.RefuseAsync(500));

        Assert.Empty((await claude.Model().FindCorrectionsAsync(Request(" Yes. "), Cancellation)).Items);
        Assert.Empty(claude.Requests);
    }

    [Theory]
    [InlineData("false", "a-key", typeof(FakeTutorModel), true)]
    [InlineData("true", "a-key", typeof(ClaudeTutorModel), true)]
    [InlineData("true", "", typeof(ClaudeTutorModel), false)]
    public async Task A_key_alone_does_not_switch_claude_on(string enabled, string key, Type expected, bool isAvailable)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:LingoHopDatabase"] = "Host=127.0.0.1;Port=1",
            ["Tutor:UseFake"] = "true",
            ["Tutor:Claude:Enabled"] = enabled,
            ["Tutor:Claude:ApiKey"] = key,
            ["Tutor:Claude:BaseUrl"] = "http://127.0.0.1:1",
        }).Build();
        await using var provider = new ServiceCollection().AddLogging().AddInfrastructure(configuration).BuildServiceProvider();

        var model = provider.GetRequiredService<ITutorModel>();

        Assert.IsType(expected, model);
        Assert.Equal(isAvailable, model.IsAvailable);
    }

    [Fact]
    public void The_examples_for_the_real_claude_make_sense()
    {
        Assert.Equal(33, CorrectionExamples.All.Count);
        Assert.Equal(33, CorrectionExamples.All.Select(example => example.Said).Distinct().Count());
        foreach (var example in CorrectionExamples.All)
        {
            var isMistake = example.Wrong is not null;
            TutorModelCorrection[] right = isMistake
                ? [new TutorModelCorrection(example.Wrong!, example.Right[0], "Why", null)]
                : [];

            Assert.Equal(isMistake, example.Right.Length > 0);
            Assert.Contains(example.Wrong ?? "", example.Said);
            Assert.True(example.IsPassedBy(right));
            Assert.False(example.IsPassedBy(isMistake ? [] : [new TutorModelCorrection("a", "b", "Why", null)]));
        }
    }

    private static TutorModelRequest Request(string said) => new(
        EnglishLevel.A2, TutorTopic.Food, [new TutorModelTurn(TutorSpeaker.Learner, said, WasInterrupted: false)]);

    private static async Task<List<TutorReplyPart>> ReadAsync(ClaudeTutorModel model, TutorModelRequest request)
    {
        List<TutorReplyPart> parts = [];
        await foreach (var part in model.ReplyAsync(request, Cancellation))
        {
            parts.Add(part);
        }

        return parts;
    }

    private static IEnumerable<string> Texts(IEnumerable<TutorReplyPart> parts) =>
        parts.OfType<TutorReplyText>().Select(part => part.Text).Where(text => text.Length > 0);

    private static TutorTokens Cost(IEnumerable<TutorReplyPart> parts) =>
        parts.OfType<TutorReplyTokens>().Aggregate(default(TutorTokens), (sum, part) => sum + part.Tokens);

    private static string Found(params (string Original, string Corrected)[] mistakes) => JsonSerializer.Serialize(new
    {
        mistakes = mistakes.Select(mistake => new
        {
            original = mistake.Original,
            corrected = mistake.Corrected,
            explanation = "Why",
            explanationRussian = "Почему.",
        }),
    });

    private sealed class ListLogger : ILogger<ClaudeTutorModel>
    {
        public ConcurrentQueue<string> Lines { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Enqueue(formatter(state, exception) + exception);
    }

    /// <summary>A web server on this computer that answers the way Claude's documentation says.</summary>
    private sealed class FakeClaude : IAsyncDisposable
    {
        private readonly WebApplication _app;
        private HttpContext _context = null!;

        private FakeClaude(WebApplication app) => _app = app;

        public string? Path { get; private set; }

        public string? Authorization { get; private set; }

        public ConcurrentQueue<JsonElement> Requests { get; } = new();

        public CancellationToken HungUp => _context.RequestAborted;

        public static async Task<FakeClaude> StartAsync(Func<FakeClaude, Task> script)
        {
            var builder = WebApplication.CreateSlimBuilder();
            builder.Logging.ClearProviders();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            var app = builder.Build();
            var claude = new FakeClaude(app);
            app.Run(async context =>
            {
                claude._context = context;
                claude.Path = context.Request.Path;
                claude.Authorization = context.Request.Headers.Authorization;
                claude.Requests.Enqueue((await JsonDocument.ParseAsync(context.Request.Body)).RootElement);
                try
                {
                    await script(claude);
                }
                catch (OperationCanceledException)
                {
                    // The learner interrupted.
                }
            });
            await app.StartAsync(Cancellation);
            return claude;
        }

        public ClaudeTutorModel Model(ILogger<ClaudeTutorModel>? logger = null) => new(
            Options.Create(new ClaudeOptions { Enabled = true, ApiKey = "test-key", BaseUrl = _app.Urls.Single() }),
            logger ?? NullLogger<ClaudeTutorModel>.Instance);

        public async Task EventAsync(string name, string json)
        {
            if (!_context.Response.HasStarted)
            {
                _context.Response.ContentType = "text/event-stream";
            }

            await _context.Response.WriteAsync($"event: {name}\ndata: {json}\n\n", HungUp);
            await _context.Response.Body.FlushAsync(HungUp);
        }

        public async Task BeginAsync(int inputTokens)
        {
            await EventAsync("message_start", $$$"""{"type":"message_start","message":{"id":"msg_1","type":"message","role":"assistant","model":"claude-haiku-5-5","content":[],"stop_reason":null,"stop_sequence":null,"usage":{"input_tokens":{{{inputTokens}}},"output_tokens":1} } }""");
            await EventAsync("content_block_start", """{"type":"content_block_start","index":0,"content_block":{"type":"text","text":""}}""");
            await EventAsync("ping", """{"type":"ping"}""");
        }

        public Task TextAsync(string text) => EventAsync(
            "content_block_delta",
            $$$"""{"type":"content_block_delta","index":0,"delta":{"type":"text_delta","text":{{{JsonSerializer.Serialize(text)}}} } }""");

        public async Task EndAsync(string stopReason, int outputTokens)
        {
            await EventAsync("content_block_stop", """{"type":"content_block_stop","index":0}""");
            await EventAsync("message_delta", $$$"""{"type":"message_delta","delta":{"stop_reason":"{{{stopReason}}}","stop_sequence":null},"usage":{"output_tokens":{{{outputTokens}}} } }""");
            await EventAsync("message_stop", """{"type":"message_stop"}""");
        }

        public void BreakOff() => _context.Abort();

        public Task MessageAsync(string? text, string stopReason = "end_turn")
        {
            object[] content = text is null
                ? []
                : [new { type = "thinking", thinking = "", signature = "s" }, new { type = "text", text }];
            return _context.Response.WriteAsJsonAsync(new
            {
                id = "msg_1",
                type = "message",
                role = "assistant",
                model = "claude-haiku-5-5",
                content,
                stop_reason = stopReason,
                stop_sequence = (string?)null,
                usage = new { input_tokens = 300, output_tokens = 90 },
            });
        }

        public Task RefuseAsync(int status)
        {
            _context.Response.StatusCode = status;
            return _context.Response.WriteAsJsonAsync(new
            {
                type = "error",
                error = new { type = "some_error", message = "No." },
            });
        }

        public ValueTask DisposeAsync() => _app.DisposeAsync();
    }
}

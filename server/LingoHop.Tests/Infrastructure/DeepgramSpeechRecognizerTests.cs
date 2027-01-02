using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using LingoHop.Application.Abstractions.Speech;
using LingoHop.Infrastructure;
using LingoHop.Infrastructure.Speech;
using LingoHop.Infrastructure.Speech.Deepgram;
using LingoHop.Infrastructure.Transcription;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace LingoHop.Tests.Infrastructure;

/// <summary>Against a stand-in on this computer; nothing here ever reaches Deepgram.</summary>
public sealed class DeepgramSpeechRecognizerTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_conversation_becomes_events_and_the_last_words_are_kept()
    {
        await using var deepgram = await FakeDeepgram.StartAsync(async server =>
        {
            await server.SendAsync("""{"type":"Connected","request_id":"r","sequence_id":0}""");
            await server.ReceiveAsync();
            await server.TurnAsync("Update", "");
            await server.TurnAsync("StartOfTurn", "I");
            await server.TurnAsync("Update", "I goed");
            await server.TurnAsync("Update", "I goed");
            await server.SendAsync("""{"type":"SomethingNew","event":"EndOfTurn","transcript":"no"}""");
            await server.SendAsync("not json");
            await server.TurnAsync("EndOfTurn", "I goed home.");
            await server.TurnAsync("Update", "");
            await server.TurnAsync("StartOfTurn", "Good");
            await server.UntilCloseStreamAsync();
            await server.TurnAsync("Update", "Goodbye");

            // As documented: no EndOfTurn for an unfinished turn, and no close status.
            await server.CloseAsync(WebSocketCloseStatus.Empty);
        });

        await using var recognition = await deepgram.Recognizer().OpenAsync(Cancellation);
        await recognition.SendAudioAsync(new byte[2560], Cancellation);

        List<SpeechHeard> heard = [];
        await foreach (var speech in recognition.ReadEventsAsync(Cancellation))
        {
            heard.Add(speech);
            if (speech is SpeechInProgress { Text: "Good" })
            {
                await recognition.CompleteAsync();
                await recognition.CompleteAsync();
                await recognition.SendAudioAsync(new byte[2560], Cancellation);
            }
        }

        Assert.Equal(
            [
                new SpeechStarted(), new SpeechInProgress("I"), new SpeechInProgress("I goed"),
                new SpeechFinished("I goed home."),
                new SpeechStarted(), new SpeechInProgress("Good"), new SpeechInProgress("Goodbye"),
                new SpeechFinished("Goodbye"),
            ],
            heard);
        Assert.Equal(["binary 2560", """{"type":"CloseStream"}"""], deepgram.Received);
    }

    [Fact]
    public async Task It_asks_for_what_it_needs_and_keeps_voices_out_of_training()
    {
        await using var deepgram = await FakeDeepgram.StartAsync(server => server.UntilCloseStreamAsync());
        await using var recognition = await deepgram.Recognizer().OpenAsync(Cancellation);

        Assert.Equal("/v2/listen", deepgram.Path);
        Assert.Equal("Token test-key", deepgram.Authorization);
        Assert.Equal(
            "?model=flux-general-en&encoding=linear16&sample_rate=16000&eot_threshold=0.8&eot_timeout_ms=7000&mip_opt_out=true",
            deepgram.Query);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task When_deepgram_breaks_off_the_words_so_far_are_kept_and_it_is_an_error(bool withMessage)
    {
        await using var deepgram = await FakeDeepgram.StartAsync(async server =>
        {
            await server.TurnAsync("StartOfTurn", "I like");
            if (withMessage)
            {
                await server.SendAsync("""{"type":"Error","code":"INTERNAL_SERVER_ERROR","description":"Oops"}""");
                await server.UntilCloseStreamAsync();
            }
        });

        await using var recognition = await deepgram.Recognizer().OpenAsync(Cancellation);
        List<SpeechHeard> heard = [];
        await Assert.ThrowsAsync<SpeechFailedException>(async () =>
        {
            await foreach (var speech in recognition.ReadEventsAsync(Cancellation))
            {
                heard.Add(speech);
            }
        });

        Assert.Equal(new SpeechFinished("I like"), heard[^1]);
    }

    [Fact]
    public async Task A_refused_key_is_an_error_that_does_not_show_the_key()
    {
        await using var deepgram = await FakeDeepgram.StartAsync(_ => Task.CompletedTask, refuseWith: 401);

        var error = await Assert.ThrowsAsync<SpeechFailedException>(() => deepgram.Recognizer().OpenAsync(Cancellation));

        Assert.DoesNotContain("test-key", error.ToString());
    }

    [Fact]
    public async Task A_silent_deepgram_does_not_hold_up_the_end()
    {
        await using var deepgram = await FakeDeepgram.StartAsync(async server =>
        {
            await server.TurnAsync("StartOfTurn", "Bye");
            await Task.Delay(Timeout.Infinite, server.Stopped);
        });

        await using var recognition = await deepgram.Recognizer().OpenAsync(Cancellation);
        List<SpeechHeard> heard = [];
        await foreach (var speech in recognition.ReadEventsAsync(Cancellation).WithCancellation(Cancellation))
        {
            heard.Add(speech);
            if (speech is SpeechInProgress)
            {
                await recognition.CompleteAsync();
            }
        }

        Assert.Equal(new SpeechFinished("Bye"), heard[^1]);
    }

    [Theory]
    [InlineData("false", "a-key", typeof(FakeSpeechRecognizer), true)]
    [InlineData("true", "a-key", typeof(DeepgramSpeechRecognizer), true)]
    [InlineData("true", "", typeof(DeepgramSpeechRecognizer), false)]
    public void A_key_alone_does_not_switch_deepgram_on(string enabled, string key, Type expected, bool isAvailable)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:LingoHopDatabase"] = "Host=127.0.0.1;Port=1",
            ["Deepgram:ApiKey"] = key,
            ["Tutor:UseFake"] = "true",
            ["Tutor:Deepgram:Enabled"] = enabled,
        }).Build();
        using var provider = new ServiceCollection().AddLogging().AddInfrastructure(configuration).BuildServiceProvider();

        var recognizer = provider.GetRequiredService<ISpeechRecognizer>();

        Assert.IsType(expected, recognizer);
        Assert.Equal(isAvailable, recognizer.IsAvailable);
    }

    /// <summary>A web server on this computer that answers the way Deepgram's documentation says.</summary>
    private sealed class FakeDeepgram : IAsyncDisposable
    {
        private readonly WebApplication _app;
        private readonly CancellationTokenSource _stop = new();
        private readonly ConcurrentQueue<string> _received = new();
        private WebSocket _socket = null!;

        private FakeDeepgram(WebApplication app) => _app = app;

        public string? Path { get; private set; }

        public string? Query { get; private set; }

        public string? Authorization { get; private set; }

        public IEnumerable<string> Received => _received;

        public CancellationToken Stopped => _stop.Token;

        public static async Task<FakeDeepgram> StartAsync(Func<FakeDeepgram, Task> script, int? refuseWith = null)
        {
            var builder = WebApplication.CreateSlimBuilder();
            builder.Logging.ClearProviders();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            var app = builder.Build();
            var deepgram = new FakeDeepgram(app);
            app.UseWebSockets();
            app.Run(async context =>
            {
                if (refuseWith is { } status)
                {
                    context.Response.StatusCode = status;
                    return;
                }

                deepgram.Path = context.Request.Path;
                deepgram.Query = context.Request.QueryString.Value;
                deepgram.Authorization = context.Request.Headers.Authorization;
                deepgram._socket = await context.WebSockets.AcceptWebSocketAsync();
                try
                {
                    await script(deepgram);
                }
                catch (Exception exception) when (exception is OperationCanceledException or WebSocketException)
                {
                    // The test is over.
                }
            });
            await app.StartAsync(Cancellation);
            return deepgram;
        }

        public DeepgramSpeechRecognizer Recognizer() => new(
            Options.Create(new DeepgramOptions { ApiKey = "test-key", BaseUrl = _app.Urls.Single() }),
            Options.Create(new DeepgramListeningOptions { Enabled = true }),
            NullLogger<DeepgramSpeechRecognizer>.Instance);

        public Task SendAsync(string json) =>
            _socket.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, true, Stopped);

        public Task TurnAsync(string turnEvent, string transcript) => SendAsync(
            $$"""{"type":"TurnInfo","request_id":"r","sequence_id":1,"event":"{{turnEvent}}","turn_index":0,"audio_window_start":0.0,"audio_window_end":1.2,"transcript":"{{transcript}}","words":[],"end_of_turn_confidence":0.1}""");

        public async Task<string> ReceiveAsync()
        {
            var buffer = new byte[64 * 1024];
            var received = await _socket.ReceiveAsync(buffer, Stopped);
            var message = received.MessageType switch
            {
                WebSocketMessageType.Text => Encoding.UTF8.GetString(buffer, 0, received.Count),
                WebSocketMessageType.Binary => $"binary {received.Count}",
                _ => "close",
            };
            _received.Enqueue(message);
            return message;
        }

        public async Task UntilCloseStreamAsync()
        {
            while (await ReceiveAsync() is var message && message != "close" && !message.Contains("CloseStream"))
            {
            }
        }

        public Task CloseAsync(WebSocketCloseStatus status) => _socket.CloseOutputAsync(status, null, Stopped);

        public async ValueTask DisposeAsync()
        {
            await _stop.CancelAsync();
            await _app.DisposeAsync();
            _stop.Dispose();
        }
    }
}

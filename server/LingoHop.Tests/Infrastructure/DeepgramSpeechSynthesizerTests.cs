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
public sealed class DeepgramSpeechSynthesizerTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_request_is_what_deepgram_documents()
    {
        string? address = null, key = null, body = null;
        await using var deepgram = await StartAsync(async context =>
        {
            address = context.Request.Method + " " + context.Request.Path + context.Request.QueryString;
            key = context.Request.Headers.Authorization;
            body = await new StreamReader(context.Request.Body).ReadToEndAsync(Cancellation);
            await context.Response.Body.WriteAsync(new byte[4], Cancellation);
        });

        await HearAsync(Voice(deepgram), "It's \"fun\"!");

        Assert.Equal(
            "POST /v1/speak?model=aura-2-thalia-en&encoding=linear16&sample_rate=24000&container=none&speed=0.9&mip_opt_out=true",
            address);
        Assert.Equal("Token test-key", key);
        Assert.Equal("It's \"fun\"!", System.Text.Json.JsonDocument.Parse(body!).RootElement.GetProperty("text").GetString());
    }

    [Fact]
    public async Task Audio_is_heard_before_it_is_complete_and_in_whole_samples()
    {
        var firstHeard = new TaskCompletionSource();
        await using var deepgram = await StartAsync(async context =>
        {
            await SendAsync(context, [1, 2, 3]);
            await firstHeard.Task.WaitAsync(TimeSpan.FromSeconds(5), Cancellation);
            await SendAsync(context, [4, 5]);
            await SendAsync(context, [.. Enumerable.Repeat((byte)6, 10_001)]);
        });

        List<byte[]> heard = [];
        await foreach (var audio in Voice(deepgram).SpeakAsync("Hi", Cancellation))
        {
            heard.Add(audio);
            firstHeard.TrySetResult();
        }

        Assert.Equal([1, 2], heard[0]);
        Assert.All(heard, audio => Assert.Equal(0, audio.Length % 2));
        Assert.Equal([1, 2, 3, 4, 5, .. Enumerable.Repeat((byte)6, 10_001)], heard.SelectMany(audio => audio));
    }

    [Theory]
    [InlineData(401)]
    [InlineData(413)]
    [InlineData(429)]
    public async Task A_refusal_is_a_failed_voice(int status)
    {
        await using var deepgram = await StartAsync(context =>
        {
            context.Response.StatusCode = status;
            return Task.CompletedTask;
        });

        await Assert.ThrowsAsync<SpeechFailedException>(() => HearAsync(Voice(deepgram), "Hi"));
    }

    [Fact]
    public async Task A_broken_connection_is_a_failed_voice()
    {
        await using var deepgram = await StartAsync(async context =>
        {
            await SendAsync(context, [1, 2]);
            context.Abort();
        });

        await Assert.ThrowsAsync<SpeechFailedException>(() => HearAsync(Voice(deepgram), "Hi"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Silence_from_deepgram_is_a_failed_voice(bool afterFirstAudio)
    {
        await using var deepgram = await StartAsync(async context =>
        {
            if (afterFirstAudio)
            {
                await SendAsync(context, [1, 2]);
            }

            await Task.Delay(Timeout.Infinite, context.RequestAborted);
        });

        await Assert.ThrowsAsync<SpeechFailedException>(
            () => HearAsync(Voice(deepgram, TimeSpan.FromMilliseconds(300)), "Hi"));
    }

    [Fact]
    public async Task Interrupting_ends_the_request()
    {
        var ended = new TaskCompletionSource();
        await using var deepgram = await StartAsync(async context =>
        {
            context.RequestAborted.Register(() => ended.TrySetResult());
            await SendAsync(context, [1, 2]);
            await Task.Delay(Timeout.Infinite, context.RequestAborted);
        });
        using var interrupt = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in Voice(deepgram).SpeakAsync("Hi", interrupt.Token))
            {
                await interrupt.CancelAsync();
            }
        });

        await ended.Task.WaitAsync(TimeSpan.FromSeconds(5), Cancellation);
    }

    [Theory]
    [InlineData("false", "a-key", typeof(FakeSpeechSynthesizer), true)]
    [InlineData("true", "a-key", typeof(DeepgramSpeechSynthesizer), true)]
    [InlineData("true", "", typeof(DeepgramSpeechSynthesizer), false)]
    public void A_key_alone_does_not_switch_deepgram_on(string enabled, string key, Type expected, bool isAvailable)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:LingoHopDatabase"] = "Host=127.0.0.1;Port=1",
            ["Deepgram:ApiKey"] = key,
            ["Tutor:UseFake"] = "true",
            ["Tutor:DeepgramVoice:Enabled"] = enabled,
        }).Build();
        using var provider = new ServiceCollection().AddLogging().AddInfrastructure(configuration).BuildServiceProvider();

        var voice = provider.GetRequiredService<ISpeechSynthesizer>();

        Assert.IsType(expected, voice);
        Assert.Equal(isAvailable, voice.IsAvailable);
    }

    private static async Task HearAsync(ISpeechSynthesizer voice, string sentence)
    {
        await foreach (var _ in voice.SpeakAsync(sentence, Cancellation))
        {
        }
    }

    private static async Task SendAsync(HttpContext context, byte[] audio)
    {
        await context.Response.Body.WriteAsync(audio, Cancellation);
        await context.Response.Body.FlushAsync(Cancellation);
    }

    private static async Task<WebApplication> StartAsync(RequestDelegate answer)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        app.Run(answer);
        await app.StartAsync(Cancellation);
        return app;
    }

    private static DeepgramSpeechSynthesizer Voice(WebApplication deepgram, TimeSpan? patience = null) => new(
        new ServiceCollection().AddHttpClient().BuildServiceProvider().GetRequiredService<IHttpClientFactory>(),
        Options.Create(new DeepgramOptions { ApiKey = "test-key", BaseUrl = deepgram.Urls.Single() }),
        Options.Create(new DeepgramVoiceOptions { Enabled = true }),
        Options.Create(new DeepgramListeningOptions()),
        NullLogger<DeepgramSpeechSynthesizer>.Instance)
    {
        Patience = patience ?? TimeSpan.FromSeconds(10),
    };
}

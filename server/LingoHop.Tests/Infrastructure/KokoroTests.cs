using LingoHop.Application.Abstractions.Speech;
using LingoHop.Infrastructure.Speech.Kokoro;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace LingoHop.Tests.Infrastructure;

public sealed class SpeakableTextTests
{
    private readonly SpeakableText _text = new(new HashSet<string>(
        ["go", "ed", "ali", "na", "ivan", "ov", "don't", "i", "said", "went", "the", "past", "form", "is", "well", "known",
            "paris", "rome", "to", "it", "at", "'s", "friend", "co-op"],
        StringComparer.OrdinalIgnoreCase));

    [Theory]
    [InlineData("The past form is \"went\".", "The past form is went .")]
    [InlineData("The past form is 'went'.", "The past form is went.")]
    [InlineData("The past form is “went”.", "The past form is went .")]
    [InlineData("I said goed!", "I said go ed!")]
    [InlineData("Alina Ivanov", "Ali na Ivan ov")]
    [InlineData("Alina's friend", "Ali na 's friend")]
    [InlineData("I don’t go.", "I don't go.")]
    [InlineData("Rome – Paris", "Rome, Paris")]
    [InlineData("Rome (Paris)", "Rome Paris")]
    [InlineData("well-known co-op", "well known co-op")]
    [InlineData("It is $3.50 at 7:30 to 15%.", "It is $3.50 at 7:30 to 15%.")]
    [InlineData("go 🙂 **to** Rome", "go to Rome")]
    [InlineData("go xz", "go x z")]
    [InlineData("🙂", "")]
    [InlineData("...", "")]
    public void Everything_is_rewritten_into_words_the_voice_knows(string sentence, string expected) =>
        Assert.Equal(expected, _text.Rewrite(sentence));
}

public sealed class KokoroSpeechSynthesizerTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public void Samples_become_16_bit_audio_without_wrapping_around() =>
        Assert.Equal(
            [0, 32767, -32767, 32767, 16383],
            System.Runtime.InteropServices.MemoryMarshal.Cast<byte, short>(
                KokoroSpeechSynthesizer.ToPcm([0f, 1f, -1f, 1.4f, 0.5f]).AsSpan()).ToArray());

    [Fact]
    public void Windows_lets_the_voice_run_at_full_speed_and_other_systems_do_not_mind() =>
        WindowsPowerSaving.TurnOffForThisProcess();

    [Fact]
    public void Missing_files_are_named() =>
        Assert.Contains(new KokoroModelFiles("no-such-folder").Missing(), file => file.EndsWith("model.onnx"));

    /// <summary>With the real model; skipped where it was not downloaded, as on CI.</summary>
    [Fact]
    public async Task The_real_voice_speaks_and_stops_at_once()
    {
        var folder = FindModel();
        Assert.SkipWhen(folder is null, "The Kokoro voice is not in models/kokoro.");

        using var voice = new KokoroSpeechSynthesizer(
            Options.Create(new KokoroOptions { ModelPath = folder! }), NullLogger<KokoroSpeechSynthesizer>.Instance);

        Assert.InRange(await DurationMsAsync(voice, "The past form is \"went\"."), 1000, 3000);
        Assert.Equal(0, await DurationMsAsync(voice, "🙂"));

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        var speaking = DurationMsAsync(
            voice, "This is a very long sentence that the learner does not want to hear to its end today.", stop.Token);
        await Task.Delay(50, Cancellation);
        var stopped = System.Diagnostics.Stopwatch.StartNew();
        await stop.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => speaking);
        Assert.InRange(stopped.ElapsedMilliseconds, 0, 200);

        // The next answer still gets its turn.
        Assert.InRange(await DurationMsAsync(voice, "Yes, of course."), 500, 3000);
    }

    private static async Task<double> DurationMsAsync(
        ISpeechSynthesizer voice, string sentence, CancellationToken? cancellationToken = null)
    {
        long bytes = 0;
        await foreach (var audio in voice.SpeakAsync(sentence, cancellationToken ?? Cancellation))
        {
            bytes += audio.Length;
        }

        return SpeechOutputFormat.DurationMs(bytes);
    }

    private static string? FindModel()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var model = Path.Combine(folder.FullName, "models", "kokoro");
            if (new KokoroModelFiles(model).Missing().Count == 0)
            {
                return model;
            }
        }

        return null;
    }
}

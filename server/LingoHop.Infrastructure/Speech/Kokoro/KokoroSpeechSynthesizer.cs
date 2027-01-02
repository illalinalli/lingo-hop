using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Channels;
using LingoHop.Application.Abstractions.Speech;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SherpaOnnx;

namespace LingoHop.Infrastructure.Speech.Kokoro;

/// <summary>
/// Speaks with Kokoro, a free voice that runs on this computer: no account, no costs, and no text
/// leaves the server. It speaks one sentence at a time, because one already uses all its threads.
/// </summary>
internal sealed class KokoroSpeechSynthesizer : ISpeechSynthesizer, IDisposable
{
    /// <summary>Small enough for a slow connection to start playing before a long clause arrived.</summary>
    private const int ChunkSamples = SpeechOutputFormat.SampleRate / 5;

    private readonly KokoroOptions _options;
    private readonly ILogger<KokoroSpeechSynthesizer> _logger;
    private readonly SemaphoreSlim _speaking = new(1);

    /// <summary>Takes seconds and half a gigabyte; starts when the tutor is first asked for.</summary>
    private readonly Task<Engine> _engine;

    public KokoroSpeechSynthesizer(IOptions<KokoroOptions> options, ILogger<KokoroSpeechSynthesizer> logger)
    {
        _options = options.Value;
        _logger = logger;
        _engine = Task.Run(Load);
    }

    public bool IsAvailable => !_engine.IsFaulted;

    public async IAsyncEnumerable<byte[]> SpeakAsync(
        string sentence,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        Engine engine;
        try
        {
            engine = await _engine.WaitAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new SpeechFailedException("The voice could not be loaded.", exception);
        }

        var text = engine.Text.Rewrite(sentence);
        if (text.Length == 0)
        {
            yield break;
        }

        // The library calls back with each clause, so the first is heard while the next is made.
        // Nothing waits for it after a cancellation: it ends by itself, and keeps its turn until then.
        var clauses = Channel.CreateUnbounded<float[]>();
        await _speaking.WaitAsync(cancellationToken);
        _ = Task.Run(() => Generate(engine.Voice, text, clauses.Writer, cancellationToken), CancellationToken.None);

        await foreach (var clause in clauses.Reader.ReadAllAsync(cancellationToken))
        {
            foreach (var samples in clause.Chunk(ChunkSamples))
            {
                yield return ToPcm(samples);
            }
        }
    }

    public void Dispose()
    {
        // The library must not be taken away from under a sentence in progress.
        _speaking.Wait();
        if (_engine.IsCompletedSuccessfully)
        {
            _engine.Result.Voice.Dispose();
        }
    }

    /// <summary>Float samples to 16-bit little-endian; the model can go slightly over the top.</summary>
    internal static byte[] ToPcm(ReadOnlySpan<float> samples)
    {
        var pcm = new byte[samples.Length * sizeof(short)];
        var target = MemoryMarshal.Cast<byte, short>(pcm.AsSpan());
        for (var i = 0; i < samples.Length; i++)
        {
            target[i] = (short)(Math.Clamp(samples[i], -1f, 1f) * short.MaxValue);
        }

        return pcm;
    }

    private void Generate(
        OfflineTts voice, string text, ChannelWriter<float[]> clauses, CancellationToken cancellationToken)
    {
        try
        {
            if (cancellationToken.IsCancellationRequested)
            {
                clauses.TryComplete();
                return;
            }

            var hasSound = false;
            var config = new OfflineTtsGenerationConfig { Sid = _options.Voice, Speed = _options.Speed };
            var audio = voice.GenerateWithConfig(text, config, (samples, count, _, _) =>
            {
                var clause = new float[count];
                Marshal.Copy(samples, clause, 0, count);
                clauses.TryWrite(clause);
                hasSound = true;
                return cancellationToken.IsCancellationRequested ? 0 : 1;
            });
            audio.Dispose();

            clauses.TryComplete(hasSound ? null : new SpeechFailedException("The voice made no sound."));
        }
        catch (Exception exception)
        {
            clauses.TryComplete(new SpeechFailedException("The voice failed.", exception));
        }
        finally
        {
            _speaking.Release();
        }
    }

    private Engine Load()
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            var files = new KokoroModelFiles(_options.ModelPath);
            var config = new OfflineTtsConfig();
            config.Model.Kokoro.Model = files.Model;
            config.Model.Kokoro.Voices = files.Voices;
            config.Model.Kokoro.Tokens = files.Tokens;
            config.Model.Kokoro.Lexicon = $"{files.Words},{KokoroModelFiles.WordPieces}";
            config.Model.NumThreads = _options.Threads;
            config.Model.Provider = "cpu";
            config.Model.Debug = 0;
            config.RuleFsts = files.NumberRules;

            var voice = new OfflineTts(config);

            // The library reports a failed load only on its own console, and any later call would
            // then take the whole server down.
            if (Handle(voice).Handle == IntPtr.Zero)
            {
                GC.SuppressFinalize(voice);
                throw new InvalidOperationException($"The voice files in {files.Folder} could not be read.");
            }

            if (voice.SampleRate != SpeechOutputFormat.SampleRate)
            {
                throw new InvalidOperationException($"The voice speaks at {voice.SampleRate} Hz.");
            }

            var text = SpeakableText.Load(files.Words, KokoroModelFiles.WordPieces);
            _logger.LogInformation(
                "Kokoro voice loaded in {Elapsed:0} ms.", Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            KeepFullSpeed();
            return new Engine(voice, text);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "The Kokoro voice could not be loaded; the tutor is not available.");
            throw;
        }
    }

    /// <summary>A slow voice is better than none, so a refusal is only noted.</summary>
    private void KeepFullSpeed()
    {
        try
        {
            WindowsPowerSaving.TurnOffForThisProcess();
        }
        catch (Win32Exception exception)
        {
            _logger.LogWarning("Windows may slow the voice down to save power: {Error}", exception.Message);
        }
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_handle")]
    private static extern ref HandleRef Handle(OfflineTts voice);

    private sealed record Engine(OfflineTts Voice, SpeakableText Text);
}

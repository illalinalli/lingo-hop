using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using LingoHop.Application.Abstractions.Speech;
using LingoHop.Infrastructure.Tutoring;
using Microsoft.Extensions.Options;

namespace LingoHop.Infrastructure.Speech;

/// <summary>
/// Stands in for a real voice in development: hums the sentence, one note per word and about as
/// long as a slow speaker would take, so timing and interruptions behave like the real thing.
/// </summary>
internal sealed class FakeSpeechSynthesizer(IOptions<TutorOptions> options) : ISpeechSynthesizer
{
    private const int SamplesPerCharacter = SpeechOutputFormat.SampleRate * 65 / 1000;
    private const int ChunkSamples = SpeechOutputFormat.SampleRate / 10;
    private const double Volume = 0.12;

    /// <summary>A little of the wait a real service has before the first sound.</summary>
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(80);

    public bool IsAvailable => options.Value.UseFake;

    public async IAsyncEnumerable<byte[]> SpeakAsync(
        string sentence,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await Task.Delay(Delay, cancellationToken);

        var samples = Hum(sentence);
        for (var start = 0; start < samples.Length; start += ChunkSamples)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var length = Math.Min(ChunkSamples, samples.Length - start);
            yield return MemoryMarshal.AsBytes(samples.AsSpan(start, length)).ToArray();
        }
    }

    private static short[] Hum(string sentence)
    {
        var samples = new short[sentence.Length * SamplesPerCharacter];
        var at = 0;
        var word = 0;
        foreach (var part in sentence.Split(' '))
        {
            // Up and down like a melody rather than one tiring tone.
            var frequency = 190 + 25 * (word++ * 2 % 5);
            var length = part.Length * SamplesPerCharacter;
            for (var i = 0; i < length; i++)
            {
                // Fades in and out, so words neither click nor run together.
                var envelope = Math.Sin(Math.PI * i / length);
                samples[at + i] = (short)(Math.Sin(2 * Math.PI * frequency * i / SpeechOutputFormat.SampleRate)
                                          * envelope * Volume * short.MaxValue);
            }

            at += length + SamplesPerCharacter;
        }

        return samples;
    }
}

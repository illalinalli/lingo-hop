using System.Runtime.InteropServices;
using System.Threading.Channels;
using LingoHop.Application.Abstractions.Speech;
using LingoHop.Infrastructure.Tutoring;
using Microsoft.Extensions.Options;

namespace LingoHop.Infrastructure.Speech;

/// <summary>
/// Stands in for a real recognizer in development. It hears <em>that</em> someone speaks, by how
/// loud the microphone is, but not what they say: every turn becomes the next line of a script.
/// </summary>
internal sealed class FakeSpeechRecognizer(IOptions<TutorOptions> options) : ISpeechRecognizer
{
    public bool IsAvailable => options.Value.UseFake;

    public bool IsFake => true;

    public Task<ISpeechRecognition> OpenAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<ISpeechRecognition>(new FakeSpeechRecognition());
}

internal sealed class FakeSpeechRecognition : ISpeechRecognition
{
    /// <summary>Speech this long counts as somebody talking, not as a click or a cough.</summary>
    private const double StartMs = 200;

    /// <summary>Silence this long ends the turn. Generous: learners stop to think.</summary>
    private const double EndMs = 1000;

    /// <summary>One more word of the script is "recognised" for this much speech.</summary>
    private const double WordMs = 250;

    /// <summary>Loudness (RMS, 0 to 1) that is speech in a quiet room.</summary>
    private const double MinSpeechLevel = 0.015;

    private static readonly string[] Script =
    [
        "I goed to a cafe with my friend yesterday.",
        "We had coffee and a big chocolate cake.",
        "Yes, I like this place very much.",
        "I goed there last week too.",
        "Tomorrow I want to go to the cinema.",
    ];

    private readonly Channel<SpeechHeard> _events = Channel.CreateUnbounded<SpeechHeard>();

    private double _noise = MinSpeechLevel / 3;
    private double _loudMs;
    private double _quietMs;
    private double _spokenMs;
    private bool _isSpeaking;
    private int _words;
    private int _line;

    public Task SendAudioAsync(ReadOnlyMemory<byte> audio, CancellationToken cancellationToken = default)
    {
        var samples = MemoryMarshal.Cast<byte, short>(audio.Span);
        if (samples.Length == 0)
        {
            return Task.CompletedTask;
        }

        double sum = 0;
        foreach (var sample in samples)
        {
            sum += (double)sample * sample;
        }

        Hear(Math.Sqrt(sum / samples.Length) / short.MaxValue, samples.Length * 1000d / SpeechInputFormat.SampleRate);
        return Task.CompletedTask;
    }

    public Task CompleteAsync()
    {
        if (_isSpeaking)
        {
            Finish();
        }

        _events.Writer.TryComplete();
        return Task.CompletedTask;
    }

    public IAsyncEnumerable<SpeechHeard> ReadEventsAsync(CancellationToken cancellationToken = default) =>
        _events.Reader.ReadAllAsync(cancellationToken);

    public async ValueTask DisposeAsync() => await CompleteAsync();

    private void Hear(double level, double ms)
    {
        // Follows the room: drops to a quieter background at once, rises to a louder one slowly.
        _noise = level < _noise ? level : _noise * 1.005;
        var isLoud = level > Math.Max(MinSpeechLevel, _noise * 3);

        _loudMs = isLoud ? _loudMs + ms : 0;
        _quietMs = isLoud ? 0 : _quietMs + ms;

        if (!_isSpeaking)
        {
            if (_loudMs >= StartMs)
            {
                _isSpeaking = true;
                _spokenMs = _loudMs;
                _words = 0;
                _events.Writer.TryWrite(new SpeechStarted());
            }

            return;
        }

        if (_quietMs >= EndMs)
        {
            Finish();
            return;
        }

        if (isLoud)
        {
            _spokenMs += ms;
            var words = Script[_line].Split(' ');
            var heard = Math.Min(words.Length, (int)(_spokenMs / WordMs));
            if (heard > _words)
            {
                _words = heard;
                _events.Writer.TryWrite(new SpeechInProgress(string.Join(' ', words[..heard])));
            }
        }
    }

    private void Finish()
    {
        _isSpeaking = false;
        _loudMs = 0;
        _events.Writer.TryWrite(new SpeechFinished(Script[_line]));
        _line = (_line + 1) % Script.Length;
    }
}

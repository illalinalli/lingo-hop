using System.Diagnostics;

namespace LingoHop.Application.Tutoring.Talking;

/// <summary>
/// Where the learner's waiting for one answer comes from: the end of their turn, the model, the
/// voice, or the way to the phone. Only for the log; holds no words of the conversation.
/// </summary>
/// <param name="endOfTurnMs">From the learner's last recognized word until their turn was over; <c>null</c> when nobody spoke before.</param>
internal sealed class ReplyTiming(double? endOfTurnMs)
{
    private readonly long _started = Stopwatch.GetTimestamp();
    private double _playedMs;
    private double _playedAtMs;

    public double? EndOfTurnMs { get; } = endOfTurnMs;

    /// <summary>The model had written something to say.</summary>
    public double? FirstTextMs { get; private set; }

    /// <summary>The voice had made the first sound.</summary>
    public double? FirstSoundMs { get; private set; }

    /// <summary>The phone began to play.</summary>
    public double? PlayingMs { get; private set; }

    /// <summary>Silence in the middle of the answer, because the next words were not ready.</summary>
    public double? GapsMs => PlayingMs is { } playing ? Math.Max(0, _playedAtMs - playing - _playedMs) : null;

    private double Now => Stopwatch.GetElapsedTime(_started).TotalMilliseconds;

    public void HasText() => FirstTextMs ??= Now;

    public void HasSound() => FirstSoundMs ??= Now;

    public void HasPlayed(double playedMs)
    {
        // The end is reported again and again; only progress counts.
        if (playedMs <= _playedMs)
        {
            return;
        }

        _playedMs = playedMs;
        _playedAtMs = Now;
        PlayingMs ??= _playedAtMs - playedMs;
    }
}

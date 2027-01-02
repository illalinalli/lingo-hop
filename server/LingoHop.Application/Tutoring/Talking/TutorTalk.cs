using System.Diagnostics;
using System.Threading.Channels;
using LingoHop.Application.Abstractions;
using LingoHop.Application.Abstractions.Speech;
using LingoHop.Application.Abstractions.Tutoring;
using LingoHop.Application.Common;
using LingoHop.Domain.Tutoring;
using LingoHop.Domain.Users;
using Microsoft.Extensions.Logging;

namespace LingoHop.Application.Tutoring.Talking;

/// <summary>
/// One live conversation: listens, lets the tutor think and speak, and stops it when the learner
/// speaks over it.
/// <para>
/// Listening, answering, correcting and the clock all run at the same time, and each only posts
/// what happened to one queue. A single loop takes it from there, so the conversation and the
/// database are never touched from two places at once.
/// </para>
/// </summary>
internal sealed class TutorTalk(
    TutorSession session,
    User learner,
    TutorDialogue dialogue,
    ITutorUsage usage,
    ISpeechRecognizer recognizer,
    ISpeechSynthesizer synthesizer,
    ITutorTalkListener listener,
    IClock clock,
    ILogger logger)
{
    private readonly Channel<Happening> _happenings = Channel.CreateUnbounded<Happening>(
        new UnboundedChannelOptions { SingleReader = true });

    private readonly CancellationTokenSource _talk = new();
    private readonly List<Task> _running = [];

    private ISpeechRecognition _recognition = null!;
    private CancellationTokenSource _input = null!;

    private TutorTalkPhase _phase = TutorTalkPhase.Listening;

    /// <summary>The answer being thought about or spoken, until what was heard of it is saved.</summary>
    private SpokenReply? _reply;
    private CancellationTokenSource? _replyStop;
    private int _replyNumber;

    /// <summary>The words recognized so far in the learner's turn, and when the last of them came.</summary>
    private string _hearing = "";
    private long? _lastWordAt;

    /// <summary>The learner's last words have no answer: it was stopped before any of it was heard.</summary>
    private bool _isAnswerLost;

    private bool _ending;
    private bool _heardEverything;
    private int _correcting;
    private Error? _error;

    /// <summary>Talking time is counted in pieces of this length, each before it is used.</summary>
    public TimeSpan Slice { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>How long the last words and corrections are waited for at the end.</summary>
    public TimeSpan EndTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <param name="input">Until the learner ends the conversation.</param>
    /// <param name="cancellationToken">The learner is gone. What was said is still saved.</param>
    public async Task<Result> RunAsync(IAsyncEnumerable<TutorTalkInput> input, CancellationToken cancellationToken)
    {
        if (await CountSliceAsync() is { } refused)
        {
            return Result.Failure(refused);
        }

        using var inputStop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _input = inputStop;

        try
        {
            _recognition = await recognizer.OpenAsync(cancellationToken);
        }
        catch (SpeechFailedException)
        {
            return Result.Failure(TutorErrors.SpeechFailed());
        }

        try
        {
            Run(() => PumpInputAsync(input, inputStop.Token));
            Run(PumpRecognitionAsync);
            Run(CountTimeAsync);

            if (session.Turns.Count == 0)
            {
                // Saved like any answer: only as far as it was heard.
                await StartReplyAsync(Opening());
            }
            else
            {
                await listener.PhaseAsync(_phase, _replyNumber);
            }

            while (!(_ending && _heardEverything && _correcting == 0))
            {
                var happening = await _happenings.Reader.ReadAsync(CancellationToken.None);
                if (happening is TimedOut)
                {
                    break;
                }

                await HandleAsync(happening);
            }

            return _error is null ? Result.Success() : Result.Failure(_error);
        }
        finally
        {
            await inputStop.CancelAsync();
            await _talk.CancelAsync();
            await StopReplyAsync();
            await Task.WhenAll(_running);
            await _recognition.DisposeAsync();
            _talk.Dispose();
        }
    }

    private async IAsyncEnumerable<string> Opening()
    {
        await Task.CompletedTask;
        yield return TutorOpenings.For(session.Topic);
    }

    private async Task HandleAsync(Happening happening)
    {
        switch (happening)
        {
            case Heard { Event: SpeechStarted }:
                await InterruptAsync();
                break;

            case Heard { Event: SpeechInProgress { Text: var text } }:
                if (text != _hearing)
                {
                    _hearing = text;
                    _lastWordAt = Stopwatch.GetTimestamp();
                }

                await listener.HearingAsync(text);
                break;

            case Heard { Event: SpeechFinished { Text: var text } }:
                await LearnerFinishedAsync(text);
                break;

            case RecognitionOver { Failed: var failed }:
                _heardEverything = true;
                if (!_ending)
                {
                    await EndAsync(failed ? TutorErrors.SpeechFailed() : null);
                }

                break;

            case Played { Playback: var playback } when playback.Reply == _reply?.Number:
                _reply.PlayedMs = Math.Clamp(playback.PlayedMs, 0, _reply.TotalMs);
                _reply.Timing.HasPlayed(_reply.PlayedMs);
                if (playback.IsOver)
                {
                    await FinishReplyAsync();
                }

                break;

            case InputOver when !_ending:
                await EndAsync(null);
                break;

            case ReplyHappening ofReply when ofReply.Reply == _reply?.Number && !_reply.IsInterrupted:
                await HandleReplyAsync(_reply, ofReply);
                break;

            case CorrectionsFound { TurnId: var turnId, Found: var found }:
                _correcting--;
                if (found is not null)
                {
                    var corrections = await dialogue.CorrectAsync(session, learner, turnId, found);
                    if (corrections.Count > 0)
                    {
                        await listener.CorrectionsAsync(turnId, [.. corrections.Select(TutorMapper.ToDto)]);
                    }
                }

                break;

            case SliceOver when !_ending:
                if (await CountSliceAsync() is { } refused)
                {
                    await EndAsync(refused);
                }

                break;

            case Broke { Exception: var exception }:
                throw new InvalidOperationException("The live conversation broke.", exception);
        }
    }

    private async Task HandleReplyAsync(SpokenReply reply, ReplyHappening happening)
    {
        switch (happening)
        {
            case SentenceBegan { Text: var text }:
                reply.Timing.HasText();
                reply.BeginSentence(text);
                await listener.SentenceAsync(reply.Number, text);
                break;

            case SentenceAudio { Audio: var audio }:
                reply.Timing.HasSound();
                reply.AddAudio(audio.Length);
                await SetPhaseAsync(TutorTalkPhase.Speaking);
                await listener.AudioAsync(reply.Number, audio);
                break;

            case SentenceEnded:
                reply.EndSentence();
                break;

            case ReplyWritten { Failed: var failed }:
                reply.IsWritten = true;
                if (failed || !reply.HasAudio)
                {
                    await listener.NoticeAsync("The tutor could not answer. Please say it again.");
                }

                await listener.ReplyEndedAsync(reply.Number);
                if (!reply.HasAudio)
                {
                    // Nothing will be played, so nobody will report the end of it.
                    await FinishReplyAsync();
                }

                break;
        }
    }

    private async Task LearnerFinishedAsync(string text)
    {
        double? endOfTurnMs = _lastWordAt is { } at ? Stopwatch.GetElapsedTime(at).TotalMilliseconds : null;
        _hearing = "";
        _lastWordAt = null;

        // What the tutor managed to say comes before what the learner just said. Normally the
        // phone has reported by now; if not, its last progress report has to do.
        await FinishReplyAsync();

        if (string.IsNullOrWhiteSpace(text))
        {
            await listener.HearingAsync("");

            // Stopped for a noise: without the answer both would wait for the other to speak.
            if (_isAnswerLost && !_ending)
            {
                await StartReplyAsync(dialogue.AnswerAsync(session, learner, _talk.Token));
            }

            return;
        }

        if (session.IsFull)
        {
            await EndAsync(TutorErrors.ConversationFull());
            return;
        }

        var turn = await dialogue.HeardAsync(session, text);
        await listener.TurnAsync(turn.ToDto());

        _correcting++;
        var finding = dialogue.FindCorrectionsAsync(session, learner, _talk.Token);
        Run(async () => Post(new CorrectionsFound(turn.Id, await FoundOrNullAsync(finding))));

        if (!_ending)
        {
            await StartReplyAsync(dialogue.AnswerAsync(session, learner, _talk.Token), endOfTurnMs);
        }
    }

    private async Task StartReplyAsync(IAsyncEnumerable<string> text, double? endOfTurnMs = null)
    {
        _isAnswerLost = false;
        var reply = new SpokenReply(++_replyNumber, endOfTurnMs);
        var stop = CancellationTokenSource.CreateLinkedTokenSource(_talk.Token);
        _reply = reply;
        _replyStop = stop;
        await SetPhaseAsync(TutorTalkPhase.Thinking);
        Run(() => SpeakReplyAsync(reply.Number, text, stop.Token));
    }

    /// <summary>The learner speaks: stop at once, and ask the phone how far it got.</summary>
    private async Task InterruptAsync()
    {
        if (_reply is null || _reply.IsInterrupted)
        {
            return;
        }

        _reply.IsInterrupted = true;
        await listener.InterruptedAsync(_reply.Number);
        await StopReplyAsync();

        if (_reply.HasAudio)
        {
            await SetPhaseAsync(TutorTalkPhase.Listening);
        }
        else
        {
            await FinishReplyAsync();
        }
    }

    /// <summary>The answer is over, however it ended: saves what was heard and listens again.</summary>
    private async Task FinishReplyAsync()
    {
        if (_reply is not { } reply)
        {
            return;
        }

        await StopReplyAsync();
        _reply = null;
        Log(reply);

        var turn = await dialogue.SpokenAsync(session, reply.HeardText(), wasInterrupted: !reply.IsHeardCompletely);
        if (turn is not null)
        {
            await listener.TurnAsync(turn.ToDto());
        }

        _isAnswerLost = turn is null && reply.IsInterrupted;
        await SetPhaseAsync(TutorTalkPhase.Listening);
    }

    private void Log(SpokenReply reply)
    {
        var timing = reply.Timing;
        logger.LogInformation(
            "Tutor answer {Number}: end of turn {EndOfTurnMs:0} ms; then first text {FirstTextMs:0} ms, first sound {FirstSoundMs:0} ms, playing {PlayingMs:0} ms; played {PlayedMs:0} of {TotalMs:0} ms, gaps {GapsMs:0} ms",
            reply.Number,
            timing.EndOfTurnMs,
            timing.FirstTextMs,
            timing.FirstSoundMs,
            timing.PlayingMs,
            reply.PlayedMs,
            reply.TotalMs,
            timing.GapsMs);
    }

    private async Task StopReplyAsync()
    {
        if (_replyStop is { } stop)
        {
            _replyStop = null;
            await stop.CancelAsync();
        }
    }

    /// <summary>Takes no more audio, and waits for the last words of what was already said.</summary>
    private async Task EndAsync(Error? error)
    {
        _ending = true;
        _error ??= error;
        await _input.CancelAsync();

        if (_reply is { } reply)
        {
            await listener.InterruptedAsync(reply.Number);
            await FinishReplyAsync();
        }

        Run(async () =>
        {
            await _recognition.CompleteAsync();
            await Task.Delay(EndTimeout, _talk.Token);
            Post(new TimedOut());
        });
    }

    private async Task SetPhaseAsync(TutorTalkPhase phase)
    {
        if (_phase != phase)
        {
            _phase = phase;
            await listener.PhaseAsync(phase, _replyNumber);
        }
    }

    private async Task<Error?> CountSliceAsync()
    {
        switch (await usage.TryUseAsync(learner.Id, clock.Today, Slice))
        {
            case TutorQuota.LearnerLimitReached:
                return TutorErrors.LearnerLimitReached(usage.LearnerDailyLimit);

            case TutorQuota.AppLimitReached:
                return TutorErrors.AppLimitReached();

            default:
                var left = await usage.GetRemainingAsync(learner.Id, clock.Today);
                await listener.TimeLeftAsync((int)left.TotalSeconds);
                return null;
        }
    }

    // ------------------------------------------------------------------
    // Running beside the loop. These only post; they never touch the conversation.
    // ------------------------------------------------------------------

    private async Task PumpInputAsync(IAsyncEnumerable<TutorTalkInput> input, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var item in input.WithCancellation(cancellationToken))
            {
                switch (item)
                {
                    case TutorTalkAudio { Chunk.Length: > 0 and <= SpeechInputFormat.MaxChunkBytes } audio:
                        await _recognition.SendAudioAsync(audio.Chunk, cancellationToken);
                        break;

                    case TutorTalkPlayback playback:
                        Post(new Played(playback));
                        break;
                }
            }
        }
        catch (Exception)
        {
            // Ended by us, the learner is gone, or the recognizer broke, which its own pump
            // reports. When the input ends is all that matters here.
        }

        Post(new InputOver());
    }

    private async Task PumpRecognitionAsync()
    {
        try
        {
            await foreach (var heard in _recognition.ReadEventsAsync(_talk.Token))
            {
                Post(new Heard(heard));
            }

            Post(new RecognitionOver(Failed: false));
        }
        catch (SpeechFailedException)
        {
            Post(new RecognitionOver(Failed: true));
        }
    }

    private async Task CountTimeAsync()
    {
        using var timer = new PeriodicTimer(Slice);
        while (await timer.WaitForNextTickAsync(_talk.Token))
        {
            Post(new SliceOver());
        }
    }

    /// <summary>Speaks the answer sentence by sentence while the rest of it is still being written.</summary>
    private async Task SpeakReplyAsync(int reply, IAsyncEnumerable<string> text, CancellationToken cancellationToken)
    {
        try
        {
            var splitter = new SentenceSplitter();
            await foreach (var piece in text.WithCancellation(cancellationToken))
            {
                foreach (var sentence in splitter.Add(piece))
                {
                    await SpeakSentenceAsync(reply, sentence, cancellationToken);
                }
            }

            if (splitter.Flush() is { } rest)
            {
                await SpeakSentenceAsync(reply, rest, cancellationToken);
            }

            Post(new ReplyWritten(reply, Failed: false));
        }
        catch (Exception exception) when (exception is TutorFailedException or SpeechFailedException)
        {
            Post(new ReplyWritten(reply, Failed: true));
        }
    }

    private async Task SpeakSentenceAsync(int reply, string sentence, CancellationToken cancellationToken)
    {
        Post(new SentenceBegan(reply, sentence));
        await foreach (var audio in synthesizer.SpeakAsync(sentence, cancellationToken))
        {
            Post(new SentenceAudio(reply, audio));
        }

        Post(new SentenceEnded(reply));
    }

    private static async Task<TutorModelCorrections?> FoundOrNullAsync(Task<TutorModelCorrections?> finding)
    {
        try
        {
            return await finding;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    private void Run(Func<Task> work)
    {
        _running.RemoveAll(task => task.IsCompleted);
        _running.Add(GuardAsync());

        async Task GuardAsync()
        {
            try
            {
                await Task.Yield();
                await work();
            }
            catch (OperationCanceledException)
            {
                // Interrupted, or the conversation is over.
            }
            catch (Exception exception)
            {
                Post(new Broke(exception));
            }
        }
    }

    private void Post(Happening happening) => _happenings.Writer.TryWrite(happening);

    private abstract record Happening;

    private sealed record Heard(SpeechHeard Event) : Happening;

    private sealed record RecognitionOver(bool Failed) : Happening;

    private sealed record Played(TutorTalkPlayback Playback) : Happening;

    private sealed record InputOver : Happening;

    private sealed record CorrectionsFound(Guid TurnId, TutorModelCorrections? Found) : Happening;

    private sealed record SliceOver : Happening;

    private sealed record TimedOut : Happening;

    private sealed record Broke(Exception Exception) : Happening;

    /// <summary>Something about one answer; ignored once that answer is over.</summary>
    private abstract record ReplyHappening(int Reply) : Happening;

    private sealed record SentenceBegan(int Reply, string Text) : ReplyHappening(Reply);

    private sealed record SentenceAudio(int Reply, byte[] Audio) : ReplyHappening(Reply);

    private sealed record SentenceEnded(int Reply) : ReplyHappening(Reply);

    private sealed record ReplyWritten(int Reply, bool Failed) : ReplyHappening(Reply);
}

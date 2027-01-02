using System.Threading.Channels;
using LingoHop.Application.Abstractions.Speech;
using LingoHop.Application.Abstractions.Tutoring;
using LingoHop.Application.Common;
using LingoHop.Application.Tutoring;
using LingoHop.Application.Tutoring.Dtos;
using LingoHop.Application.Tutoring.Talking;
using LingoHop.Application.Tutoring.UseCases;
using LingoHop.Domain.Tutoring;
using LingoHop.Domain.Users;
using Microsoft.Extensions.Logging.Abstractions;

namespace LingoHop.Tests.Application;

/// <summary>Whole live conversations, with a scripted microphone, model, voice and phone.</summary>
public sealed class TutorTalkTests
{
    private readonly User _learner = TestData.User(1);
    private readonly TutorSession _session;
    private readonly FakeTutorBrain _model = new();
    private readonly ScriptedRecognizer _ears = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly ActiveTutorTalks _talks = new();
    private readonly Phone _phone = new();
    private FakeTutorUsage _usage = new();

    public TutorTalkTests()
    {
        _session = TutorSession.Start(_learner.Id, TutorTopic.Food, DateTimeOffset.UnixEpoch);
        _session.AddTutorTurn("Hi!", wasInterrupted: false, DateTimeOffset.UnixEpoch);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private IEnumerable<string> Said => _session.Transcript.Select(turn => turn.Text);

    [Fact]
    public async Task The_learner_speaks_the_tutor_answers_and_listens_again()
    {
        var talk = TalkAsync();
        _ears.Hear(new SpeechStarted());
        _ears.Hear(new SpeechInProgress("I like"));
        _ears.Hear(new SpeechFinished("I like soup"));

        await _phone.SeesAsync("ended 1");
        _phone.Plays(1, 1800, isOver: true);
        await _phone.SeesAsync("Listening 1");
        _phone.HangUp();

        Assert.True((await talk).IsSuccess);
        Assert.Equal(["Hi!", "I like soup", "Nice! Which one?"], Said);
        Assert.False(_session.Transcript.Last().WasInterrupted);
        Assert.Equal(
            [
                "hearing I like", "turn I like soup", "Thinking 1", "sentence Nice!", "Speaking 1", "audio 1",
                "sentence Which one?", "audio 1", "ended 1", "turn Nice! Which one?", "Listening 1",
            ],
            _phone.Seen.Where(seen => !seen.StartsWith("time") && seen != "Listening 0"));
    }

    [Fact]
    public async Task The_tutor_opens_a_new_conversation_aloud()
    {
        var session = TutorSession.Start(_learner.Id, TutorTopic.Food, DateTimeOffset.UnixEpoch);
        var talk = TalkAsync(session);

        await _phone.SeesAsync("ended 1");
        Assert.Empty(session.Turns);
        _phone.Plays(1, 60_000, isOver: true);
        _phone.HangUp();
        await talk;

        Assert.Equal("Hi! Let's talk about food. What do you like to eat?", Assert.Single(session.Turns).Text);
    }

    [Fact]
    public async Task The_first_sentence_is_spoken_while_the_model_still_writes()
    {
        _model.Hold = new TaskCompletionSource();
        var talk = TalkAsync();
        _ears.Hear(new SpeechFinished("I like soup"));

        await _phone.SeesAsync("audio 1");
        Assert.DoesNotContain("ended 1", _phone.Seen);

        _model.Hold.SetResult();
        await _phone.SeesAsync("ended 1");
        _phone.HangUp();
        await talk;
    }

    [Fact]
    public async Task Speaking_over_the_tutor_keeps_only_the_words_that_were_heard()
    {
        var talk = TalkAsync();
        _ears.Hear(new SpeechFinished("I like soup"));
        await _phone.SeesAsync("ended 1");

        _ears.Hear(new SpeechStarted());
        await _phone.SeesAsync("interrupted 1");

        // "Nice!" takes 500 ms, and "Which" is over after another 500.
        _phone.Plays(1, 1050, isOver: true);
        await _phone.SeesAsync("turn Nice! Which");
        _ears.Hear(new SpeechFinished("Wait"));
        await _phone.SeesAsync("turn Wait");
        _phone.HangUp();
        await talk;

        var heard = _session.Transcript.ElementAt(2);
        Assert.Equal(("Nice! Which", true), (heard.Text, heard.WasInterrupted));
        Assert.Equal("Wait", _session.Transcript.ElementAt(3).Text);
    }

    [Fact]
    public async Task Interrupting_stops_the_model_too()
    {
        _model.Hold = new TaskCompletionSource();
        var talk = TalkAsync();
        _ears.Hear(new SpeechFinished("I like soup"));
        await _phone.SeesAsync("audio 1");

        _ears.Hear(new SpeechStarted());
        await _phone.SeesAsync("interrupted 1");
        _model.Hold.SetResult();
        _phone.Plays(1, 500, isOver: true);
        _phone.HangUp();
        await talk;

        Assert.Equal(["Hi!", "I like soup", "Nice!"], Said);
        Assert.True(_session.Transcript.Last().WasInterrupted);
        Assert.DoesNotContain("sentence Which one?", _phone.Seen);
    }

    [Fact]
    public async Task The_learner_can_stop_the_tutor_with_a_button()
    {
        _model.Hold = new TaskCompletionSource();
        var talk = TalkAsync();
        _ears.Hear(new SpeechFinished("I like soup"));
        await _phone.SeesAsync("audio 1");

        _phone.Plays(1, 500, isOver: true);
        await _phone.SeesAsync("Listening 1");
        _phone.HangUp();
        await talk;

        Assert.True(_session.Transcript.Last().WasInterrupted);
    }

    [Fact]
    public async Task Speaking_on_before_the_answer_leaves_no_tutor_turn()
    {
        var talk = TalkAsync();
        _ears.Hear(new SpeechFinished("I like"));
        _ears.Hear(new SpeechStarted());
        _ears.Hear(new SpeechFinished("soup"));
        await _phone.SeesAsync("ended 2");
        _phone.Plays(2, 1800, isOver: true);
        _phone.HangUp();
        await talk;

        // The first answer may have got as far as its audio, but none of it was played.
        Assert.Equal(["Hi!", "I like", "soup", "Nice! Which one?"], Said);
    }

    [Fact]
    public async Task Without_a_final_report_the_last_progress_counts()
    {
        var talk = TalkAsync();
        _ears.Hear(new SpeechFinished("I like soup"));
        await _phone.SeesAsync("ended 1");
        _phone.Plays(1, 500, isOver: false);
        _phone.HangUp();
        await talk;

        Assert.Equal("Nice!", Said.Last());
        Assert.True(_session.Transcript.Last().WasInterrupted);
    }

    [Fact]
    public async Task Reports_about_an_old_answer_are_ignored()
    {
        var talk = TalkAsync();
        _ears.Hear(new SpeechFinished("One"));
        await _phone.SeesAsync("ended 1");
        _phone.Plays(1, 1800, isOver: true);
        await _phone.SeesAsync("Listening 1");
        _ears.Hear(new SpeechFinished("Two"));
        await _phone.SeesAsync("ended 2");

        _phone.Plays(1, 1800, isOver: true);
        _phone.Plays(2, 500, isOver: true);
        _phone.HangUp();
        await talk;

        Assert.Equal(["Hi!", "One", "Nice! Which one?", "Two", "Nice!"], Said);
    }

    [Fact]
    public async Task Noise_is_not_a_turn()
    {
        var talk = TalkAsync();
        _ears.Hear(new SpeechStarted());
        _ears.Hear(new SpeechFinished(" "));
        await _phone.SeesAsync("hearing ");
        _phone.HangUp();
        await talk;

        Assert.Equal(["Hi!"], Said);
    }

    [Fact]
    public async Task An_answer_lost_to_a_noise_is_given_again()
    {
        _model.Hold = new TaskCompletionSource();
        var talk = TalkAsync();
        _ears.Hear(new SpeechFinished("I like soup"));
        _ears.Hear(new SpeechStarted());
        _ears.Hear(new SpeechFinished(""));
        _model.Hold.SetResult();
        await _phone.SeesAsync("ended 2");
        _phone.Plays(2, 1800, isOver: true);
        _phone.HangUp();
        await talk;

        Assert.Equal(["Hi!", "I like soup", "Nice! Which one?"], Said);
    }

    [Fact]
    public async Task Corrections_arrive_beside_the_answer()
    {
        _model.Corrections = [new("I goed", "I went", "Irregular verb.", null)];
        var talk = TalkAsync();
        _ears.Hear(new SpeechFinished("I goed home"));
        await _phone.SeesAsync("corrected I went");
        _phone.HangUp();
        await talk;

        Assert.Equal("I went", Assert.Single(_session.Transcript.ElementAt(1).Corrections).Corrected);
    }

    [Fact]
    public async Task When_the_model_fails_the_learner_is_told_and_can_go_on()
    {
        _model.Error = new TutorFailedException("Overloaded.");
        var talk = TalkAsync();
        _ears.Hear(new SpeechFinished("Hello"));
        await _phone.SeesAsync("Listening 1");
        Assert.Contains("notice The tutor could not answer. Please say it again.", _phone.Seen);

        _model.Error = null;
        _ears.Hear(new SpeechFinished("Hello?"));
        await _phone.SeesAsync("ended 2");
        _phone.HangUp();

        Assert.True((await talk).IsSuccess);
    }

    [Fact]
    public async Task Words_still_being_recognised_at_the_end_are_saved_but_not_answered()
    {
        _ears.LastWords = "Goodbye";
        var talk = TalkAsync();
        _phone.HangUp();
        await talk;

        Assert.Equal(["Hi!", "Goodbye"], Said);
        Assert.DoesNotContain("Thinking 1", _phone.Seen);
    }

    [Fact]
    public async Task Time_is_counted_while_talking_and_ends_the_conversation()
    {
        _usage = new FakeTutorUsage { LearnerDailyLimit = TimeSpan.FromMilliseconds(90) };
        var talk = TalkAsync(slice: TimeSpan.FromMilliseconds(30));

        var result = await talk.WaitAsync(TimeSpan.FromSeconds(5), Cancellation);

        Assert.Equal("tutor.daily_limit", result.Error?.Code);
        Assert.Equal(TimeSpan.FromMilliseconds(90), _usage.Used);
    }

    [Fact]
    public async Task Running_out_of_time_keeps_what_was_heard()
    {
        _usage = new FakeTutorUsage { LearnerDailyLimit = TimeSpan.FromMilliseconds(400) };
        var talk = TalkAsync(slice: TimeSpan.FromMilliseconds(200));
        _ears.Hear(new SpeechFinished("I like soup"));
        await _phone.SeesAsync("audio 1");
        _phone.Plays(1, 500, isOver: false);

        Assert.Equal("tutor.daily_limit", (await talk).Error?.Code);
        Assert.Equal("Nice!", Said.Last());
        Assert.Contains("interrupted 1", _phone.Seen);
    }

    [Fact]
    public async Task Without_time_left_nothing_starts()
    {
        _usage.Used = TimeSpan.FromMinutes(15);

        Assert.Equal("tutor.daily_limit", (await TalkAsync()).Error?.Code);
        Assert.Empty(_phone.Seen);
    }

    [Fact]
    public async Task A_broken_recognizer_ends_the_conversation()
    {
        var talk = TalkAsync();
        _ears.Break();

        Assert.Equal("tutor.speech_failed", (await talk).Error?.Code);
    }

    [Fact]
    public async Task Audio_reaches_the_recognizer_but_not_oversized_chunks()
    {
        var talk = TalkAsync();
        _phone.Sends(new TutorTalkAudio(new byte[3200]));
        _phone.Sends(new TutorTalkAudio(new byte[SpeechInputFormat.MaxChunkBytes + 2]));
        _phone.Sends(new TutorTalkAudio([]));
        _phone.HangUp();
        await talk;

        Assert.Equal(1, _ears.Chunks);
    }

    [Fact]
    public async Task One_learner_has_one_conversation_at_a_time_and_only_their_own()
    {
        _talks.TryClaim(_learner.Id);
        Assert.Equal("tutor.already_talking", (await UseCaseAsync(_learner)).Error?.Code);

        _talks.Release(_learner.Id);
        Assert.Equal("tutor.not_found", (await UseCaseAsync(TestData.User(2))).Error?.Code);

        _phone.HangUp();
        Assert.True((await UseCaseAsync(_learner)).IsSuccess);
        Assert.True(_talks.TryClaim(_learner.Id));
    }

    [Fact]
    public async Task A_learner_who_is_not_allowed_uses_no_time()
    {
        var result = await UseCaseAsync(_learner, isAllowed: false);

        Assert.Equal("tutor.not_open", result.Error?.Code);
        Assert.Equal(TimeSpan.Zero, _usage.Used);
    }

    private Task<Result> TalkAsync(TutorSession? session = null, TimeSpan? slice = null) =>
        new TutorTalk(
            session ?? _session,
            _learner,
            new TutorDialogue(_model, _usage, _unitOfWork, new FakeClock()),
            _usage,
            _ears,
            new ScriptedVoice(),
            _phone,
            new FakeClock(),
            NullLogger.Instance) { Slice = slice ?? TimeSpan.FromSeconds(10) }
        .RunAsync(_phone.Input, Cancellation);

    private Task<Result> UseCaseAsync(User caller, bool isAllowed = true) =>
        new TalkToTutorUseCase(
                new FakeCurrentLearner(caller),
                new FakeTutorSessions(_session),
                new TutorDialogue(_model, _usage, _unitOfWork, new FakeClock()),
                _model,
                _usage,
                new FakeTutorAccess(isAllowed),
                _ears,
                new ScriptedVoice(),
                _talks,
                new FakeClock(),
                NullLogger<TalkToTutorUseCase>.Instance)
            .ExecuteAsync(_session.Id, _phone.Input, _phone, Cancellation);

    /// <summary>The learner's side: writes down what it is told, and sends what the test says.</summary>
    private sealed class Phone : ITutorTalkListener
    {
        private readonly Channel<TutorTalkInput> _input = Channel.CreateUnbounded<TutorTalkInput>();
        private readonly List<string> _seen = [];

        public IAsyncEnumerable<TutorTalkInput> Input => _input.Reader.ReadAllAsync();

        public IReadOnlyList<string> Seen
        {
            get
            {
                lock (_seen)
                {
                    return [.. _seen];
                }
            }
        }

        public void Sends(TutorTalkInput input) => _input.Writer.TryWrite(input);

        public void Plays(int reply, double playedMs, bool isOver) =>
            Sends(new TutorTalkPlayback(reply, playedMs, isOver));

        public void HangUp() => _input.Writer.TryComplete();

        public async Task SeesAsync(string what)
        {
            for (var i = 0; i < 500 && !Seen.Contains(what); i++)
            {
                await Task.Delay(10, Cancellation);
            }

            Assert.Contains(what, Seen);
        }

        public Task PhaseAsync(TutorTalkPhase phase, int reply) => See($"{phase} {reply}");

        public Task HearingAsync(string text) => See($"hearing {text}");

        public Task TurnAsync(TutorTurnDto turn) => See($"turn {turn.Text}");

        public Task SentenceAsync(int reply, string text) => See($"sentence {text}");

        public Task AudioAsync(int reply, byte[] audio) => See($"audio {reply}");

        public Task ReplyEndedAsync(int reply) => See($"ended {reply}");

        public Task InterruptedAsync(int reply) => See($"interrupted {reply}");

        public Task CorrectionsAsync(Guid turnId, IReadOnlyList<TutorCorrectionDto> corrections) =>
            See($"corrected {corrections[0].Corrected}");

        public Task TimeLeftAsync(int seconds) => See($"time {seconds}");

        public Task NoticeAsync(string message) => See($"notice {message}");

        private Task See(string what)
        {
            lock (_seen)
            {
                _seen.Add(what);
            }

            return Task.CompletedTask;
        }
    }
}

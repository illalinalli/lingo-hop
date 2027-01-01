using LingoHop.Application.Abstractions.Tutoring;
using LingoHop.Application.Tutoring;
using LingoHop.Application.Tutoring.UseCases;
using LingoHop.Domain.Tutoring;
using LingoHop.Domain.Users;
using LingoHop.Infrastructure.Tutoring;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace LingoHop.Tests.Application;

public sealed class TutorTests
{
    private readonly User _learner = TestData.User(1);
    private readonly TutorSession _session;
    private readonly FakeTutorSessions _sessions;
    private readonly FakeTutorUsage _usage = new();
    private readonly FakeTutorBrain _model = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly TutorDialogue _dialogue;

    public TutorTests()
    {
        _session = TutorSession.Start(_learner.Id, TutorTopic.Food, DateTimeOffset.UnixEpoch);
        _session.AddTutorTurn("Hi!", wasInterrupted: false, DateTimeOffset.UnixEpoch);
        _sessions = new FakeTutorSessions(_session);
        _dialogue = new TutorDialogue(_model, _usage, _unitOfWork, new FakeClock());
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_new_conversation_is_empty_and_uses_no_time()
    {
        var result = await new StartTutorSessionUseCase(
                new FakeCurrentLearner(_learner), _sessions, _unitOfWork, new FakeClock())
            .ExecuteAsync(new StartTutorSessionCommand("travel"), Cancellation);

        Assert.Equal("Travel", result.Value.Topic);
        Assert.Empty(result.Value.Turns);
        Assert.Equal(TimeSpan.Zero, _usage.Used);
    }

    [Theory]
    [InlineData("Politics")]
    [InlineData("1")]
    [InlineData(null)]
    public async Task An_unknown_topic_is_refused(string? topic)
    {
        var result = await new StartTutorSessionUseCase(
                new FakeCurrentLearner(_learner), _sessions, _unitOfWork, new FakeClock())
            .ExecuteAsync(new StartTutorSessionCommand(topic!), Cancellation);

        Assert.Equal("tutor.topic", result.Error?.Code);
    }

    [Fact]
    public async Task The_status_tells_the_time_left_today()
    {
        _usage.Used = TimeSpan.FromMinutes(5);

        var result = await new GetTutorStatusUseCase(
                new FakeCurrentLearner(_learner), _model, new ScriptedRecognizer(), new ScriptedVoice(), _usage,
                new FakeTutorAccess(), new FakeClock())
            .ExecuteAsync(Cancellation);

        Assert.Equal((900, 600), (result.Value.DailyLimitSeconds, result.Value.RemainingTodaySeconds));
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    public async Task The_learner_is_told_when_a_part_is_not_real(bool model, bool recognizer, bool expected)
    {
        var result = await new GetTutorStatusUseCase(
                new FakeCurrentLearner(_learner),
                new FakeTutorBrain { IsFake = model },
                new ScriptedRecognizer { IsFake = recognizer },
                new ScriptedVoice(),
                _usage,
                new FakeTutorAccess(),
                new FakeClock())
            .ExecuteAsync(Cancellation);

        Assert.Equal(expected, result.Value.HasTestParts);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Only_allowed_learners_see_the_tutor_as_available(bool isAllowed)
    {
        var result = await new GetTutorStatusUseCase(
                new FakeCurrentLearner(_learner), _model, new ScriptedRecognizer(), new ScriptedVoice(), _usage,
                new FakeTutorAccess(isAllowed), new FakeClock())
            .ExecuteAsync(Cancellation);

        Assert.Equal(isAllowed, result.Value.IsAvailable);
    }

    [Theory]
    [InlineData(null, null, false)]
    [InlineData("1", null, true)]
    [InlineData("2", null, false)]
    [InlineData(null, "true", true)]
    public void Nobody_is_allowed_until_the_settings_say_so(string? id, string? openToEveryone, bool expected)
    {
        var options = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Tutor:AllowedTelegramIds:0"] = id ?? "77",
                ["Tutor:OpenToEveryone"] = openToEveryone ?? "false",
            })
            .Build()
            .GetSection(TutorOptions.SectionName)
            .Get<TutorOptions>()!;

        Assert.Equal(expected, new TutorAccess(Options.Create(options)).IsAllowed(_learner));
        Assert.False(new TutorAccess(Options.Create(new TutorOptions())).IsAllowed(_learner));
    }

    [Fact]
    public async Task The_tutor_answers_piece_by_piece_at_the_learners_level()
    {
        _learner.ChangeEnglishLevel(EnglishLevel.B1);
        await _dialogue.HeardAsync(_session, "I like soup", Cancellation);

        var pieces = await ReadAsync();

        Assert.Equal(["Nice! ", "Which one?"], pieces);
        Assert.Equal(EnglishLevel.B1, _model.LastRequest?.Level);
        Assert.Equal("I like soup", _model.LastRequest?.Turns[^1].Text);
        Assert.Equal(new TutorTokens(100, 20), _usage.Tokens);
    }

    [Fact]
    public async Task The_answer_is_not_saved_until_it_was_spoken()
    {
        await _dialogue.HeardAsync(_session, "I like soup", Cancellation);
        await ReadAsync();
        Assert.Equal(2, _session.Turns.Count);

        await _dialogue.SpokenAsync(_session, "Nice! Which one?", wasInterrupted: false, Cancellation);

        Assert.Equal("Nice! Which one?", _session.Transcript.Last().Text);
    }

    [Fact]
    public async Task An_interrupted_answer_keeps_only_what_was_heard_and_the_model_knows()
    {
        await _dialogue.HeardAsync(_session, "I like soup", Cancellation);
        await foreach (var _ in _dialogue.AnswerAsync(_session, _learner, Cancellation))
        {
            break;
        }

        await _dialogue.SpokenAsync(_session, "Nice!", wasInterrupted: true, Cancellation);
        await _dialogue.HeardAsync(_session, "Wait", Cancellation);
        await ReadAsync();

        Assert.Equal(new TutorModelTurn(TutorSpeaker.Tutor, "Nice!", true), _model.LastRequest?.Turns[^2]);
    }

    [Fact]
    public async Task Tokens_of_an_interrupted_answer_are_counted()
    {
        await _dialogue.HeardAsync(_session, "Hello", Cancellation);
        await foreach (var _ in _dialogue.AnswerAsync(_session, _learner, Cancellation))
        {
            break;
        }

        // Only what the model had reported by then.
        Assert.Equal(new TutorTokens(100, 0), _usage.Tokens);
    }

    [Fact]
    public async Task An_answer_nobody_heard_leaves_no_turn()
    {
        await _dialogue.HeardAsync(_session, "Hello", Cancellation);
        await _dialogue.SpokenAsync(_session, " ", wasInterrupted: true, Cancellation);

        Assert.Equal(2, _session.Turns.Count);
    }

    [Fact]
    public async Task When_the_model_fails_what_the_learner_said_is_kept_and_they_can_go_on()
    {
        _model.Error = new TutorFailedException("Overloaded.");
        await _dialogue.HeardAsync(_session, "Hello", Cancellation);
        await Assert.ThrowsAsync<TutorFailedException>(ReadAsync);

        _model.Error = null;
        await _dialogue.HeardAsync(_session, "Hello?", Cancellation);
        await ReadAsync();

        Assert.Equal(["Hi!", "Hello", "Hello?"], _model.LastRequest!.Turns.Select(turn => turn.Text));
    }

    [Fact]
    public async Task Corrections_are_saved_on_the_learners_turn()
    {
        var turn = await _dialogue.HeardAsync(_session, "I goed home", Cancellation);
        _model.Corrections = [new("I goed", "I went", "Irregular verb.", "Неправильный глагол.")];

        var found = await _dialogue.FindCorrectionsAsync(_session, _learner, Cancellation);
        await _dialogue.CorrectAsync(_session, _learner, turn.Id, found!, Cancellation);

        Assert.Equal("I went", Assert.Single(turn.Corrections).Corrected);
        Assert.Equal(new TutorTokens(50, 10), _usage.Tokens);
    }

    [Fact]
    public async Task Odd_corrections_are_dropped()
    {
        var turn = await _dialogue.HeardAsync(_session, "Hello", Cancellation);
        _model.Corrections =
        [
            new("same", "same ", "Nothing changed.", null),
            new("a", "b", "", null),
            new("a", new string('b', 1001), "Too long.", null),
            new("1", "one", "x", " "),
            new("2", "two", "x", null),
            new("3", "three", "x", null),
            new("4", "four", "x", null),
        ];

        var found = await _dialogue.FindCorrectionsAsync(_session, _learner, Cancellation);
        var saved = await _dialogue.CorrectAsync(_session, _learner, turn.Id, found!, Cancellation);

        Assert.Equal(["one", "two", "three"], saved.Select(correction => correction.Corrected));
    }

    [Fact]
    public async Task Failing_to_correct_does_not_disturb_the_conversation()
    {
        await _dialogue.HeardAsync(_session, "Hello", Cancellation);
        _model.Error = new TutorFailedException("Overloaded.");

        Assert.Null(await _dialogue.FindCorrectionsAsync(_session, _learner, Cancellation));
    }

    [Fact]
    public async Task Very_long_speech_is_shortened_instead_of_lost()
    {
        var turn = await _dialogue.HeardAsync(_session, new string('a', 5000), Cancellation);

        Assert.Equal(TutorSession.MaxTurnLength, turn.Text.Length);
    }

    [Fact]
    public async Task The_model_sees_only_the_latest_turns()
    {
        for (var i = 0; i < 30; i++)
        {
            await _dialogue.HeardAsync(_session, $"Turn {i}", Cancellation);
        }

        await ReadAsync();

        Assert.Equal(TutorDialogue.HistoryLength, _model.LastRequest?.Turns.Count);
        Assert.Equal("Turn 29", _model.LastRequest?.Turns[^1].Text);
    }

    [Fact]
    public async Task A_conversation_does_not_exist_for_anyone_but_its_owner()
    {
        var stranger = new FakeCurrentLearner(TestData.User(2));

        var read = await new GetTutorSessionUseCase(stranger, _sessions).ExecuteAsync(_session.Id, Cancellation);
        var deleted = await new DeleteTutorSessionUseCase(stranger, _sessions, new ActiveTutorTalks(), _unitOfWork)
            .ExecuteAsync(_session.Id, Cancellation);

        Assert.Equal("tutor.not_found", read.Error?.Code);
        Assert.Equal("tutor.not_found", deleted.Error?.Code);
        Assert.Single(_sessions.Items);
    }

    [Fact]
    public async Task The_owner_can_delete_a_conversation()
    {
        var result = await new DeleteTutorSessionUseCase(
                new FakeCurrentLearner(_learner), _sessions, new ActiveTutorTalks(), _unitOfWork)
            .ExecuteAsync(_session.Id, Cancellation);

        Assert.True(result.IsSuccess);
        Assert.Empty(_sessions.Items);
    }

    [Fact]
    public async Task Nothing_is_deleted_while_the_learner_is_talking()
    {
        var talks = new ActiveTutorTalks();
        talks.TryClaim(_learner.Id);

        var result = await new DeleteTutorSessionUseCase(
                new FakeCurrentLearner(_learner), _sessions, talks, _unitOfWork)
            .ExecuteAsync(_session.Id, Cancellation);

        Assert.Equal("tutor.already_talking", result.Error?.Code);
        Assert.Single(_sessions.Items);
    }

    private async Task<List<string>> ReadAsync()
    {
        List<string> pieces = [];
        await foreach (var piece in _dialogue.AnswerAsync(_session, _learner, Cancellation))
        {
            pieces.Add(piece);
        }

        return pieces;
    }
}

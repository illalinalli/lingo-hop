using LingoHop.Domain.Common;
using LingoHop.Domain.Tutoring;

namespace LingoHop.Tests.Domain;

public sealed class TutorSessionTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly TutorSession _session = TutorSession.Start(Guid.NewGuid(), TutorTopic.Food, Now);

    [Fact]
    public void A_new_conversation_is_empty() => Assert.Empty(_session.Turns);

    [Fact]
    public void Turns_are_kept_in_the_order_they_were_said()
    {
        _session.AddLearnerTurn(" I like soup ", Now.AddMinutes(1));
        _session.AddTutorTurn("Great!", wasInterrupted: false, Now.AddMinutes(2));

        Assert.Equal(["I like soup", "Great!"], _session.Transcript.Select(turn => turn.Text));
        Assert.Equal(Now.AddMinutes(2), _session.LastTurnAtUtc);
    }

    [Fact]
    public void A_learner_can_go_on_when_the_tutor_has_not_answered()
    {
        _session.AddLearnerTurn("Hello", Now);
        _session.AddLearnerTurn("Are you there?", Now);

        Assert.Equal(2, _session.Turns.Count);
    }

    [Fact]
    public void An_interrupted_answer_is_marked()
    {
        _session.AddLearnerTurn("Hello", Now);

        Assert.True(_session.AddTutorTurn("Well, I", wasInterrupted: true, Now).WasInterrupted);
    }

    [Fact]
    public void Corrections_can_arrive_after_later_turns()
    {
        var turn = _session.AddLearnerTurn("I goed home", Now);
        _session.AddTutorTurn("Nice!", wasInterrupted: false, Now);
        _session.AddLearnerTurn("Yes", Now);

        _session.Correct(turn.Id, [Correction()]);

        Assert.Equal("I went", Assert.Single(turn.Corrections).Corrected);
        Assert.Throws<DomainException>(() => _session.Correct(turn.Id, [Correction()]));
    }

    [Fact]
    public void Only_learner_turns_of_this_conversation_are_corrected()
    {
        var tutorTurn = _session.AddTutorTurn("Hi!", wasInterrupted: false, Now);

        Assert.Throws<DomainException>(() => _session.Correct(tutorTurn.Id, [Correction()]));
        Assert.Throws<DomainException>(() => _session.Correct(Guid.NewGuid(), [Correction()]));
    }

    [Fact]
    public void A_turn_gets_at_most_three_corrections()
    {
        var turn = _session.AddLearnerTurn("I goed home", Now);

        Assert.Throws<DomainException>(() =>
            _session.Correct(turn.Id, [Correction(), Correction(), Correction(), Correction()]));
        Assert.Empty(turn.Corrections);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_turn_needs_text(string text) =>
        Assert.Throws<DomainException>(() => _session.AddLearnerTurn(text, Now));

    [Fact]
    public void A_full_conversation_still_has_room_for_the_last_answer()
    {
        while (!_session.IsFull)
        {
            _session.AddLearnerTurn("Hello", Now);
        }

        Assert.Throws<DomainException>(() => _session.AddLearnerTurn("One more", Now));
        _session.AddTutorTurn("Goodbye!", wasInterrupted: false, Now);
        Assert.Equal(TutorSession.MaxTurns, _session.Turns.Count);
    }

    private static TutorCorrection Correction() => new("I goed", "I went", "Irregular verb.", null);
}

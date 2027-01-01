using LingoHop.Domain.Common;
using LingoHop.Domain.Study;
using LingoHop.Domain.Study.Events;

namespace LingoHop.Tests.Domain;

public sealed class StudySessionTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly Guid _first = Guid.NewGuid();
    private readonly Guid _second = Guid.NewGuid();

    [Fact]
    public void Cards_are_asked_in_the_given_order()
    {
        var session = Start();

        Assert.Equal(_first, session.CurrentCard?.CardId);
        session.Grade(_first, known: true, Now);
        Assert.Equal(_second, session.CurrentCard?.CardId);
    }

    [Fact]
    public void Grading_the_last_card_completes_the_lesson_and_awards_experience()
    {
        var session = Start();

        session.Grade(_first, known: true, Now);
        session.Grade(_second, known: false, Now);

        Assert.Equal(StudySessionStatus.Completed, session.Status);
        // 10 per answered card, plus 5 for the known one.
        Assert.Equal(25, session.ExperienceEarned);
        var completed = Assert.Single(session.DomainEvents.OfType<StudySessionCompletedDomainEvent>());
        Assert.Equal(25, completed.ExperienceEarned);
        Assert.Equal(2, completed.AnsweredCards);
    }

    [Fact]
    public void A_card_cannot_be_graded_twice()
    {
        var session = Start();
        session.Grade(_first, known: true, Now);

        Assert.Throws<DomainException>(() => session.Grade(_first, known: true, Now));
    }

    [Fact]
    public void Finishing_early_rewards_only_what_was_answered()
    {
        var session = Start();
        session.Grade(_first, known: true, Now);

        session.Complete(Now);

        Assert.Equal(15, session.ExperienceEarned);
    }

    [Fact]
    public void A_lesson_with_no_answers_cannot_be_completed() =>
        Assert.Throws<DomainException>(() => Start().Complete(Now));

    [Fact]
    public void Discarding_the_last_unanswered_card_completes_the_lesson()
    {
        var session = Start();
        session.Grade(_first, known: true, Now);

        session.DiscardCard(_second, Now);

        Assert.Equal(StudySessionStatus.Completed, session.Status);
    }

    [Fact]
    public void Discarding_every_card_abandons_the_lesson()
    {
        var session = Start();

        session.DiscardCard(_first, Now);
        session.DiscardCard(_second, Now);

        Assert.Equal(StudySessionStatus.Abandoned, session.Status);
        Assert.Equal(0, session.ExperienceEarned);
    }

    private StudySession Start() => StudySession.Start(Guid.NewGuid(), Guid.NewGuid(), [_first, _second], Now);
}

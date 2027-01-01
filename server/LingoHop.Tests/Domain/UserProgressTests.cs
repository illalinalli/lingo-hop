using LingoHop.Domain.Users;

namespace LingoHop.Tests.Domain;

public sealed class UserProgressTests
{
    private static readonly DateOnly Monday = new(2027, 1, 4);

    private readonly User _user = TestData.User(1);

    [Fact]
    public void Studying_on_consecutive_days_grows_the_streak()
    {
        Study(Monday);
        Study(Monday);
        Study(Monday.AddDays(1));

        Assert.Equal(2, _user.Streak.CurrentOn(Monday.AddDays(1)));
    }

    [Fact]
    public void The_streak_survives_until_the_end_of_the_next_day()
    {
        Study(Monday);

        Assert.Equal(1, _user.Streak.CurrentOn(Monday.AddDays(1)));
        Assert.Equal(0, _user.Streak.CurrentOn(Monday.AddDays(2)));
    }

    [Fact]
    public void A_missed_day_restarts_the_streak_but_keeps_the_longest()
    {
        Study(Monday);
        Study(Monday.AddDays(1));
        Study(Monday.AddDays(3));

        Assert.Equal(1, _user.Streak.Current);
        Assert.Equal(2, _user.Streak.Longest);
    }

    [Fact]
    public void Experience_waits_until_the_daily_goal_is_reached()
    {
        Study(Monday, cards: 6, experience: 60);
        Assert.Equal(0, _user.Experience.Value);
        Assert.Equal(60, _user.PendingExperienceOn(Monday));

        Study(Monday, cards: 4, experience: 40);
        Assert.Equal(100, _user.Experience.Value);
        Assert.Equal(0, _user.PendingExperienceOn(Monday));
    }

    [Fact]
    public void Lowering_the_goal_releases_waiting_experience()
    {
        Study(Monday, cards: 6, experience: 60);

        _user.ChangeDailyGoal(5, Monday);

        Assert.Equal(60, _user.Experience.Value);
    }

    [Fact]
    public void Experience_from_a_missed_goal_does_not_carry_over()
    {
        Study(Monday, cards: 6, experience: 60);

        Study(Monday.AddDays(1), cards: 10, experience: 100);

        Assert.Equal(100, _user.Experience.Value);
    }

    [Theory]
    [InlineData(499, 1, 499)]
    [InlineData(500, 2, 0)]
    [InlineData(1250, 3, 250)]
    public void Every_500_points_are_a_level(int points, int level, int intoLevel)
    {
        var experience = ExperiencePoints.Create(points);

        Assert.Equal(level, experience.Level);
        Assert.Equal(intoLevel, experience.PointsIntoLevel);
    }

    private void Study(DateOnly day, int cards = 1, int experience = 10) =>
        _user.RegisterCompletedSession(cards, experience, day);
}

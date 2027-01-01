using LingoHop.Application.Abstractions;
using LingoHop.Application.Abstractions.Security;
using LingoHop.Application.Users;
using LingoHop.Domain.Users;

namespace LingoHop.Tests.Application;

public sealed class CurrentLearnerTests
{
    private readonly FakeUsers _users = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    [Fact]
    public async Task The_first_visit_registers_the_learner()
    {
        var user = await Learner().GetAsync(TestContext.Current.CancellationToken);

        Assert.Same(user, Assert.Single(_users.Items));
        Assert.Equal("Alina", user.Profile.FirstName);
    }

    [Fact]
    public async Task Losing_the_race_to_register_uses_the_user_the_other_request_created()
    {
        var winner = TestData.User(42);
        _unitOfWork.OnSave = () =>
        {
            _users.Items.Add(winner);
            throw new UniqueConstraintViolationException("ix_users_telegram_id", new InvalidOperationException());
        };

        var user = await Learner().GetAsync(TestContext.Current.CancellationToken);

        Assert.Same(winner, user);
        // The user that lost must not be left behind for the next save.
        Assert.Same(winner, Assert.Single(_users.Items));
    }

    [Fact]
    public async Task A_constraint_violation_with_no_such_user_is_not_swallowed()
    {
        _unitOfWork.OnSave = () =>
            throw new UniqueConstraintViolationException("something_else", new InvalidOperationException());

        await Assert.ThrowsAsync<UniqueConstraintViolationException>(
            () => Learner().GetAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_changed_telegram_name_is_saved()
    {
        _users.Add(TestData.User(42));

        var user = await Learner().GetAsync(TestContext.Current.CancellationToken);

        Assert.Equal("Alina", user.Profile.FirstName);
        Assert.Equal(1, _unitOfWork.Saves);
    }

    private CurrentLearner Learner() =>
        new(new FakeTelegramUser(new TelegramIdentity(42, "Alina")), _users, _unitOfWork, new FakeClock());
}

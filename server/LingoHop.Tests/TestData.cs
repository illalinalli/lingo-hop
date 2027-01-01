using LingoHop.Domain.Users;

namespace LingoHop.Tests;

internal static class TestData
{
    public static User User(long telegramId) => LingoHop.Domain.Users.User.Register(
        TelegramUserId.Create(telegramId),
        TelegramProfile.Create("Learner"),
        DateTimeOffset.UnixEpoch);
}

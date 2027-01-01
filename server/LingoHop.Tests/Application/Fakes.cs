using LingoHop.Application.Abstractions;
using LingoHop.Application.Abstractions.Security;
using LingoHop.Application.Abstractions.Transcription;
using LingoHop.Domain.Conversations;
using LingoHop.Domain.Users;

namespace LingoHop.Tests.Application;

internal sealed class FakeClock : IClock
{
    public DateTimeOffset UtcNow => new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    public DateOnly Today => DateOnly.FromDateTime(UtcNow.UtcDateTime);
}

internal sealed class FakeCurrentLearner(User user) : ICurrentLearner
{
    public Task<User> GetAsync(CancellationToken cancellationToken = default) => Task.FromResult(user);
}

internal sealed class FakeTelegramUser(TelegramIdentity identity) : ICurrentTelegramUser
{
    public bool IsAuthenticated => true;

    public TelegramIdentity Identity => identity;
}

/// <summary>Counts saves; <see cref="OnSave"/> can make one fail or look at the state being saved.</summary>
internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public Action? OnSave { get; set; }

    public int Saves { get; private set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Saves++;
        OnSave?.Invoke();
        return Task.FromResult(1);
    }
}

internal sealed class FakeUsers(params User[] users) : IUserRepository
{
    public List<User> Items { get; } = [.. users];

    public Task<User?> FindByTelegramIdAsync(TelegramUserId telegramId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.FirstOrDefault(user => user.TelegramId == telegramId));

    public Task<User?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.FirstOrDefault(user => user.Id == id));

    public Task<User?> FindByInviteCodeAsync(InviteCode inviteCode, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.FirstOrDefault(user => user.InviteCode == inviteCode));

    public Task<IReadOnlyList<User>> ListByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<User>>([.. Items.Where(user => ids.Contains(user.Id))]);

    public Task<IReadOnlyList<User>> SearchAsync(
        string text,
        long? telegramId,
        Guid excludedUserId,
        int limit,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public void Add(User user) => Items.Add(user);

    public void Discard(User user) => Items.Remove(user);
}

internal sealed class FakeConversations(params ConversationSession[] sessions) : IConversationSessionRepository
{
    public Task<ConversationSession?> FindByIdAsync(Guid sessionId, CancellationToken cancellationToken = default) =>
        Task.FromResult(sessions.FirstOrDefault(session => session.Id == sessionId));

    public Task<IReadOnlyList<ConversationSession>> ListForParticipantAsync(
        Guid userId,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public void Add(ConversationSession session) => throw new NotSupportedException();
}

internal sealed class FakeTranscription(Func<Task<IReadOnlyList<TranscribedUtterance>>> transcribe) : ITranscriptionService
{
    public bool IsAvailable => true;

    public Task<IReadOnlyList<TranscribedUtterance>> TranscribeAsync(
        Stream audio,
        string contentType,
        CancellationToken cancellationToken = default) => transcribe();
}

using System.Runtime.CompilerServices;
using System.Threading.Channels;
using LingoHop.Application.Abstractions.Speech;
using LingoHop.Application.Abstractions.Tutoring;
using LingoHop.Domain.Tutoring;
using LingoHop.Domain.Users;

namespace LingoHop.Tests.Application;

internal sealed class FakeTutorBrain : ITutorModel
{
    public bool IsAvailable => true;

    public bool IsFake { get; init; }

    public Exception? Error { get; set; }

    /// <summary>Set to make the model stop after its first sentence until this completes.</summary>
    public TaskCompletionSource? Hold { get; set; }

    public IReadOnlyList<TutorModelCorrection> Corrections { get; set; } = [];

    public TutorModelRequest? LastRequest { get; private set; }

    public async IAsyncEnumerable<TutorReplyPart> ReplyAsync(
        TutorModelRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        LastRequest = request;
        await Task.Yield();
        if (Error is not null)
        {
            throw Error;
        }

        yield return new TutorReplyTokens(new TutorTokens(100, 0));
        yield return new TutorReplyText("Nice! ");
        if (Hold is not null)
        {
            await Hold.Task.WaitAsync(cancellationToken);
        }

        yield return new TutorReplyText("Which one?");
        yield return new TutorReplyTokens(new TutorTokens(0, 20));
    }

    public Task<TutorModelCorrections> FindCorrectionsAsync(
        TutorModelRequest request,
        CancellationToken cancellationToken = default) =>
        Error is null
            ? Task.FromResult(new TutorModelCorrections(Corrections, new TutorTokens(50, 10)))
            : Task.FromException<TutorModelCorrections>(Error);
}

internal sealed class FakeTutorAccess(bool isAllowed = true) : ITutorAccess
{
    public bool IsAllowed(User learner) => isAllowed;
}

internal sealed class FakeTutorUsage : ITutorUsage
{
    public TimeSpan Used { get; set; }

    public TutorTokens Tokens { get; private set; }

    public TimeSpan LearnerDailyLimit { get; init; } = TimeSpan.FromMinutes(15);

    public Task<TutorQuota> TryUseAsync(
        Guid userId,
        DateOnly day,
        TimeSpan slice,
        CancellationToken cancellationToken = default)
    {
        if (Used + slice > LearnerDailyLimit)
        {
            return Task.FromResult(TutorQuota.LearnerLimitReached);
        }

        Used += slice;
        return Task.FromResult(TutorQuota.Granted);
    }

    public Task RecordTokensAsync(
        Guid userId,
        DateOnly day,
        TutorTokens tokens,
        CancellationToken cancellationToken = default)
    {
        Tokens += tokens;
        return Task.CompletedTask;
    }

    public Task<TimeSpan> GetRemainingAsync(
        Guid userId,
        DateOnly day,
        CancellationToken cancellationToken = default) => Task.FromResult(LearnerDailyLimit - Used);
}

internal sealed class FakeTutorSessions(params TutorSession[] sessions) : ITutorSessionRepository
{
    public List<TutorSession> Items { get; } = [.. sessions];

    public Task<TutorSession?> FindByIdAsync(Guid sessionId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.FirstOrDefault(session => session.Id == sessionId));

    public Task<IReadOnlyList<TutorSession>> ListByOwnerAsync(
        Guid ownerUserId,
        int limit,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public void Add(TutorSession session) => Items.Add(session);

    public void Remove(TutorSession session) => Items.Remove(session);
}

/// <summary>Hears exactly what the test says it hears.</summary>
internal sealed class ScriptedRecognizer : ISpeechRecognizer, ISpeechRecognition
{
    private readonly Channel<SpeechHeard> _events = Channel.CreateUnbounded<SpeechHeard>();

    public bool IsAvailable { get; init; } = true;

    public bool IsFake { get; init; }

    public int Chunks { get; private set; }

    /// <summary>What is recognised only once the audio is over.</summary>
    public string? LastWords { get; set; }

    public void Hear(SpeechHeard heard) => _events.Writer.TryWrite(heard);

    public void Break() => _events.Writer.TryComplete(new SpeechFailedException("Gone."));

    public Task<ISpeechRecognition> OpenAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<ISpeechRecognition>(this);

    public Task SendAudioAsync(ReadOnlyMemory<byte> audio, CancellationToken cancellationToken = default)
    {
        Chunks++;
        return Task.CompletedTask;
    }

    public Task CompleteAsync()
    {
        if (LastWords is { } words)
        {
            LastWords = null;
            Hear(new SpeechFinished(words));
        }

        _events.Writer.TryComplete();
        return Task.CompletedTask;
    }

    public IAsyncEnumerable<SpeechHeard> ReadEventsAsync(CancellationToken cancellationToken = default) =>
        _events.Reader.ReadAllAsync(cancellationToken);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

/// <summary>Speaks 100 ms per character, in one piece.</summary>
internal sealed class ScriptedVoice : ISpeechSynthesizer
{
    public const int MsPerCharacter = 100;

    public bool IsAvailable => true;

    public async IAsyncEnumerable<byte[]> SpeakAsync(
        string sentence,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await Task.Yield();
        cancellationToken.ThrowIfCancellationRequested();
        yield return new byte[sentence.Length * MsPerCharacter * SpeechOutputFormat.SampleRate / 1000 * 2];
    }
}

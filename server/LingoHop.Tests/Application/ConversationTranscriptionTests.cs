using LingoHop.Application.Abstractions;
using LingoHop.Application.Abstractions.Transcription;
using LingoHop.Application.Common;
using LingoHop.Application.Conversations;
using LingoHop.Application.Conversations.Dtos;
using LingoHop.Application.Conversations.UseCases;
using LingoHop.Domain.Conversations;
using LingoHop.Domain.Users;

namespace LingoHop.Tests.Application;

public sealed class ConversationTranscriptionTests
{
    private readonly User _owner = TestData.User(1);
    private readonly User _friend = TestData.User(2);
    private readonly ConversationSession _session;
    private readonly ActiveTranscriptionRegistry _registry = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    public ConversationTranscriptionTests() =>
        _session = ConversationSession.Start(_owner.Id, [_friend.Id], DateTimeOffset.UnixEpoch);

    [Fact]
    public async Task An_upload_stores_the_transcript_by_speaker()
    {
        var result = await UploadAsync(() => Utterances(new(0, "Hello", 0, 500), new(1, "Hi", 600, 900)));

        Assert.True(result.IsSuccess);
        Assert.Equal("Ready", result.Value.Status);
        Assert.Equal(["Speaker 1", "Speaker 2"], result.Value.Segments.Select(segment => segment.SpeakerLabel));
        AssertNotClaimed();
    }

    [Fact]
    public async Task A_failed_transcription_can_be_sent_again()
    {
        var failed = await UploadAsync(() => throw new TranscriptionFailedException("No answer."));
        Assert.Equal("Failed", failed.Value.Status);

        var retried = await UploadAsync(() => Utterances(new TranscribedUtterance(0, "Hello", 0, 500)));
        Assert.Equal("Ready", retried.Value.Status);
    }

    [Theory]
    [InlineData(typeof(OperationCanceledException))]
    [InlineData(typeof(IOException))]
    public async Task An_unexpected_error_is_reported_but_does_not_leave_the_conversation_stuck(Type type)
    {
        var error = (Exception)Activator.CreateInstance(type)!;

        var thrown = await Assert.ThrowsAnyAsync<Exception>(() => UploadAsync(() => throw error));

        Assert.Same(error, thrown);
        Assert.Equal(ConversationSessionStatus.Failed, _session.Status);
        AssertNotClaimed();
    }

    [Fact]
    public async Task Reading_a_conversation_whose_upload_was_interrupted_makes_it_retryable()
    {
        // As a server restart leaves it: stored as Processing, with nobody transcribing.
        _session.BeginProcessing();

        var result = await ReadAsync(_friend);

        Assert.Equal("Failed", result.Value.Status);
        Assert.Equal(1, _unitOfWork.Saves);
        AssertNotClaimed();
    }

    [Fact]
    public async Task Reading_during_an_upload_leaves_it_alone()
    {
        string? seen = null;

        var result = await UploadAsync(async () =>
        {
            seen = (await ReadAsync(_friend)).Value.Status;
            return await Utterances(new TranscribedUtterance(0, "Hello", 0, 500));
        });

        Assert.Equal("Processing", seen);
        Assert.Equal("Ready", result.Value.Status);
    }

    [Fact]
    public async Task Reading_just_as_an_upload_finishes_does_not_report_a_failure()
    {
        _session.BeginProcessing();
        _unitOfWork.OnSave = () => throw new ConcurrencyConflictException(new InvalidOperationException());

        var result = await ReadAsync(_owner);

        Assert.Equal("Processing", result.Value.Status);
        AssertNotClaimed();
    }

    [Fact]
    public async Task A_stranger_is_told_the_conversation_does_not_exist_and_changes_nothing()
    {
        _session.BeginProcessing();

        var result = await ReadAsync(TestData.User(3));

        Assert.Equal(ErrorType.NotFound, result.Error?.Type);
        Assert.Equal(ConversationSessionStatus.Processing, _session.Status);
    }

    private Task<Result<ConversationDto>> UploadAsync(Func<Task<IReadOnlyList<TranscribedUtterance>>> transcribe) =>
        new UploadConversationAudioUseCase(
                new FakeCurrentLearner(_owner),
                new FakeUsers(_owner, _friend),
                new FakeConversations(_session),
                new FakeTranscription(transcribe),
                _registry,
                _unitOfWork)
            .ExecuteAsync(
                _session.Id,
                new UploadConversationAudioCommand(Stream.Null, "audio/webm;codecs=opus", 1000),
                TestContext.Current.CancellationToken);

    private Task<Result<ConversationDto>> ReadAsync(User viewer) =>
        new GetConversationUseCase(
                new FakeCurrentLearner(viewer),
                new FakeUsers(_owner, _friend),
                new FakeConversations(_session),
                _registry,
                _unitOfWork)
            .ExecuteAsync(_session.Id, TestContext.Current.CancellationToken);

    private void AssertNotClaimed() => Assert.True(_registry.TryClaim(_session.Id));

    private static Task<IReadOnlyList<TranscribedUtterance>> Utterances(params TranscribedUtterance[] utterances) =>
        Task.FromResult<IReadOnlyList<TranscribedUtterance>>(utterances);
}

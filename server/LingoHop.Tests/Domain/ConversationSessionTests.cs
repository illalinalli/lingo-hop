using LingoHop.Domain.Common;
using LingoHop.Domain.Conversations;

namespace LingoHop.Tests.Domain;

public sealed class ConversationSessionTests
{
    private static readonly TranscriptLine Hello = new("Speaker 1", "Hello", 0, 500);

    private readonly ConversationSession _session =
        ConversationSession.Start(Guid.NewGuid(), [Guid.NewGuid()], DateTimeOffset.UnixEpoch);

    [Fact]
    public void One_to_three_friends_can_be_invited()
    {
        Assert.Throws<DomainException>(() => Start(0));
        Assert.Equal(4, Start(3).Participants.Count);
        Assert.Throws<DomainException>(() => Start(4));
    }

    [Fact]
    public void A_transcript_makes_the_conversation_ready_and_final()
    {
        _session.BeginProcessing();
        _session.CompleteTranscription([new("Speaker 2", "Hi", 600, 900), Hello]);

        Assert.Equal(ConversationSessionStatus.Ready, _session.Status);
        Assert.Equal(["Hello", "Hi"], _session.Transcript.Select(segment => segment.Text));
        Assert.Throws<DomainException>(_session.BeginProcessing);
    }

    [Fact]
    public void A_failed_transcription_can_be_retried()
    {
        _session.BeginProcessing();
        Assert.False(_session.CanAcceptRecording);

        _session.FailTranscription();

        Assert.True(_session.CanAcceptRecording);
    }

    [Fact]
    public void A_transcript_with_an_invalid_line_is_refused_as_a_whole()
    {
        _session.BeginProcessing();

        Assert.Throws<DomainException>(() =>
            _session.CompleteTranscription([Hello, new("Speaker 1", "Backwards", 900, 100)]));

        Assert.Empty(_session.Segments);
        Assert.Equal(ConversationSessionStatus.Processing, _session.Status);
    }

    [Fact]
    public void Going_live_and_saying_nothing_does_not_use_the_conversation_up()
    {
        _session.StartLive();
        _session.EndLive();

        Assert.Equal(ConversationSessionStatus.Open, _session.Status);
    }

    [Fact]
    public void An_interrupted_live_stream_continues_its_transcript()
    {
        _session.StartLive();
        _session.AddLiveUtterance(Hello);

        _session.StartLive();
        _session.AddLiveUtterance(new("Speaker 1", "Again", 1500, 2000));
        _session.EndLive();

        Assert.Equal(2, _session.Segments.Count);
        Assert.Equal(ConversationSessionStatus.Ready, _session.Status);
    }

    private static ConversationSession Start(int friends) => ConversationSession.Start(
        Guid.NewGuid(),
        [.. Enumerable.Range(0, friends).Select(_ => Guid.NewGuid())],
        DateTimeOffset.UnixEpoch);
}

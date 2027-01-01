using LingoHop.Application.Abstractions;
using LingoHop.Application.Abstractions.Transcription;
using LingoHop.Application.Common;
using LingoHop.Application.Conversations.Dtos;
using LingoHop.Domain.Conversations;

namespace LingoHop.Application.Conversations.UseCases;

/// <summary>
/// Transcribes a conversation while it is spoken. Microphone audio is passed through to the
/// transcription service and never kept; every finished utterance is saved to the transcript
/// straight away and handed to the listener, and so is the utterance in progress, as it grows.
/// <para>
/// The session is <c>Live</c> while this runs, and <c>Ready</c> afterwards - or <c>Open</c>
/// again if nothing was said. A stream that was cut off can be started again: it continues
/// the transcript after what was already saved.
/// </para>
/// </summary>
public sealed class TranscribeConversationLiveUseCase(
    ICurrentLearner currentLearner,
    IConversationSessionRepository conversations,
    ILiveTranscriptionService transcription,
    ActiveTranscriptionRegistry registry,
    IUnitOfWork unitOfWork)
{
    /// <summary>A live stream is stopped after this long, so a forgotten phone does not run up the bill.</summary>
    public static readonly TimeSpan MaxDuration = TimeSpan.FromHours(1);

    /// <summary>Space left between a cut-off stream's transcript and the one that continues it.</summary>
    private const int ResumeGapMs = 1000;

    /// <param name="sessionId">The conversation.</param>
    /// <param name="audio">
    /// Chunks of audio in <see cref="LiveAudioFormat"/>, until the caller stops. Chunks that are
    /// empty or larger than <see cref="LiveAudioFormat.MaxChunkBytes"/> are skipped.
    /// </param>
    /// <param name="listener">Receives what is recognised.</param>
    /// <param name="cancellationToken">
    /// The caller went away. The audio stops, but what was already said is still transcribed and saved.
    /// </param>
    public async Task<Result> ExecuteAsync(
        Guid sessionId,
        IAsyncEnumerable<byte[]> audio,
        ILiveTranscriptListener listener,
        CancellationToken cancellationToken = default)
    {
        var viewer = await currentLearner.GetAsync(cancellationToken);

        var session = await conversations.FindByIdAsync(sessionId, cancellationToken);
        if (session is null || !session.HasParticipant(viewer.Id))
        {
            return Result.Failure(ConversationErrors.NotFound(sessionId));
        }

        if (!transcription.IsAvailable)
        {
            return Result.Failure(ConversationErrors.TranscriptionUnavailable());
        }

        if (!session.CanStartLive)
        {
            return Result.Failure(session.Status == ConversationSessionStatus.Ready
                ? ConversationErrors.AlreadyTranscribed()
                : ConversationErrors.TranscriptionInProgress());
        }

        if (!registry.TryClaim(sessionId))
        {
            return Result.Failure(ConversationErrors.LiveInProgress());
        }

        try
        {
            return await RunAsync(session, audio, listener, cancellationToken);
        }
        finally
        {
            registry.Release(sessionId);
        }
    }

    private async Task<Result> RunAsync(
        ConversationSession session,
        IAsyncEnumerable<byte[]> audio,
        ILiveTranscriptListener listener,
        CancellationToken cancellationToken)
    {
        session.StartLive();
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            // An upload claimed the session between loading it and now.
            return Result.Failure(ConversationErrors.TranscriptionInProgress());
        }

        var offsetMs = session.TranscriptEndMs == 0 ? 0 : session.TranscriptEndMs + ResumeGapMs;

        try
        {
            await using var stream = await transcription.OpenAsync(cancellationToken);

            using var audioStop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            audioStop.CancelAfter(MaxDuration);
            var pump = PumpAudioAsync(audio, stream, audioStop.Token);

            try
            {
                // Not tied to the caller: when they drop, the audio stops, and whatever they said
                // before that is still transcribed and saved. The stream itself bounds the wait.
                await foreach (var recognised in stream.ReadEventsAsync(CancellationToken.None))
                {
                    switch (recognised)
                    {
                        case LiveInterimTranscript interim:
                            await listener.InterimAsync(new LiveInterimDto
                            {
                                Speaker = interim.Speaker,
                                SpeakerLabel = ConversationMapper.SpeakerLabelFor(interim.Speaker),
                                Text = interim.Text,
                            });
                            break;

                        case LiveFinalTranscript { Utterance: var utterance }:
                            var segment = session.AddLiveUtterance(new TranscriptLine(
                                ConversationMapper.SpeakerLabelFor(utterance.Speaker),
                                utterance.Text,
                                utterance.StartMs + offsetMs,
                                utterance.EndMs + offsetMs));

                            // Saved one by one, so a dropped connection loses nothing already said.
                            await unitOfWork.SaveChangesAsync(CancellationToken.None);

                            await listener.FinalAsync(new LiveUtteranceDto
                            {
                                Id = segment.Id,
                                Speaker = utterance.Speaker,
                                SpeakerLabel = segment.SpeakerLabel,
                                Text = segment.Text,
                                StartMs = segment.StartMs,
                                EndMs = segment.EndMs,
                            });
                            break;
                    }
                }
            }
            finally
            {
                await audioStop.CancelAsync();
                await pump;
            }

            return Result.Success();
        }
        catch (TranscriptionFailedException)
        {
            return Result.Failure(ConversationErrors.LiveTranscriptionFailed());
        }
        finally
        {
            session.EndLive();
            await unitOfWork.SaveChangesAsync(CancellationToken.None);
        }
    }

    /// <summary>
    /// Passes the caller's audio on until they stop, drop or run out of time, then tells the
    /// stream the audio is over. Never throws: when the audio ends is all that matters here.
    /// </summary>
    private static async Task PumpAudioAsync(
        IAsyncEnumerable<byte[]> audio,
        ILiveTranscriptionStream stream,
        CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var chunk in audio.WithCancellation(cancellationToken))
            {
                if (chunk.Length is 0 or > LiveAudioFormat.MaxChunkBytes)
                {
                    continue;
                }

                await stream.SendAudioAsync(chunk, cancellationToken);
            }
        }
        catch (Exception)
        {
            // Stopped, dropped, timed out, the caller's stream failed, or the transcription
            // stream broke (which the event loop reports). Whatever arrived before is still
            // transcribed.
        }
        finally
        {
            await stream.CompleteAsync();
        }
    }
}

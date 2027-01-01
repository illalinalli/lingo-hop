using LingoHop.Application.Abstractions;
using LingoHop.Application.Abstractions.Transcription;
using LingoHop.Application.Common;
using LingoHop.Application.Conversations.Dtos;
using LingoHop.Domain.Conversations;
using LingoHop.Domain.Users;

namespace LingoHop.Application.Conversations.UseCases;

/// <param name="Audio">The recording, read once and streamed to the transcription service.</param>
/// <param name="ContentType">Its MIME type, e.g. <c>audio/webm;codecs=opus</c>.</param>
/// <param name="Length">Its size in bytes, when the client said.</param>
public sealed record UploadConversationAudioCommand(Stream Audio, string? ContentType, long? Length);

/// <summary>
/// Transcribes a conversation's recording and stores the transcript split by speaker.
/// The recording is passed straight through to the transcription service and never kept.
/// The session ends up <c>Ready</c>, or <c>Failed</c> - in which case uploading again retries.
/// </summary>
public sealed class UploadConversationAudioUseCase(
    ICurrentLearner currentLearner,
    IUserRepository users,
    IConversationSessionRepository conversations,
    ITranscriptionService transcription,
    ActiveTranscriptionRegistry registry,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<ConversationDto>> ExecuteAsync(
        Guid sessionId,
        UploadConversationAudioCommand command,
        CancellationToken cancellationToken = default)
    {
        var viewer = await currentLearner.GetAsync(cancellationToken);

        var session = await conversations.FindByIdAsync(sessionId, cancellationToken);
        if (session is null || !session.HasParticipant(viewer.Id))
        {
            return ConversationErrors.NotFound(sessionId);
        }

        if (Validate(command) is { } invalid)
        {
            return invalid;
        }

        if (!transcription.IsAvailable)
        {
            return ConversationErrors.TranscriptionUnavailable();
        }

        if (!session.CanAcceptRecording)
        {
            return session.Status == ConversationSessionStatus.Ready
                ? ConversationErrors.AlreadyTranscribed()
                : ConversationErrors.TranscriptionInProgress();
        }

        if (!registry.TryClaim(sessionId))
        {
            return ConversationErrors.TranscriptionInProgress();
        }

        try
        {
            return await TranscribeAsync(session, command, cancellationToken);
        }
        finally
        {
            registry.Release(sessionId);
        }
    }

    private async Task<Result<ConversationDto>> TranscribeAsync(
        ConversationSession session,
        UploadConversationAudioCommand command,
        CancellationToken cancellationToken)
    {
        // Claim the session before the slow part, so a second upload racing this one is
        // refused instead of transcribing the conversation twice.
        session.BeginProcessing();
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return ConversationErrors.TranscriptionInProgress();
        }

        try
        {
            var utterances = await transcription.TranscribeAsync(
                command.Audio,
                command.ContentType!,
                cancellationToken);

            session.CompleteTranscription(
            [
                .. utterances.Select(utterance => new TranscriptLine(
                    ConversationMapper.SpeakerLabelFor(utterance.Speaker),
                    utterance.Text,
                    utterance.StartMs,
                    utterance.EndMs)),
            ]);
        }
        catch (Exception exception)
        {
            // Never leave the session stuck in Processing, whatever went wrong - the learner may
            // also have closed the app mid-upload - so it can be retried.
            session.FailTranscription();
            await unitOfWork.SaveChangesAsync(CancellationToken.None);

            if (exception is not TranscriptionFailedException)
            {
                throw;
            }

            return await ToDtoAsync(session, cancellationToken);
        }

        // The transcript is paid for by now: keep it even if the caller has gone away.
        await unitOfWork.SaveChangesAsync(CancellationToken.None);

        return await ToDtoAsync(session, cancellationToken);
    }

    private static Error? Validate(UploadConversationAudioCommand command)
    {
        if (command.Length is null)
        {
            return ConversationErrors.AudioLengthRequired();
        }

        if (command.Length <= 0)
        {
            return ConversationErrors.AudioMissing();
        }

        if (command.Length > ConversationAudio.MaxBytes)
        {
            return ConversationErrors.AudioTooLarge();
        }

        return ConversationAudio.IsSupported(command.ContentType)
            ? null
            : ConversationErrors.AudioFormatNotSupported(command.ContentType);
    }

    private async Task<ConversationDto> ToDtoAsync(ConversationSession session, CancellationToken cancellationToken)
    {
        var people = (await users.ListByIdsAsync([.. session.Participants.Select(p => p.UserId)], cancellationToken))
            .ToDictionary(user => user.Id);

        return session.ToDto(people);
    }
}

using LingoHop.Application.Common;
using LingoHop.Domain.Conversations;

namespace LingoHop.Application.Conversations;

/// <summary>Failures the conversation use cases can return, in one place.</summary>
public static class ConversationErrors
{
    public static Error NotFound(Guid sessionId) =>
        Error.NotFound("conversation.not_found", $"Conversation {sessionId} was not found.");

    public static Error ParticipantCount() =>
        Error.Validation(
            "conversation.participant_count",
            $"Pick between {ConversationSession.MinInvitedParticipants} and " +
            $"{ConversationSession.MaxInvitedParticipants} friends to talk with.");

    public static Error DuplicateParticipant() =>
        Error.Validation("conversation.duplicate_participant", "Each friend can be picked only once.");

    public static Error CannotInviteSelf() =>
        Error.Validation("conversation.self", "You are already part of your own conversation.");

    public static Error NotAFriend(Guid userId) =>
        Error.Validation("conversation.not_a_friend", $"User {userId} is not in your friends.");

    public static Error AudioMissing() =>
        Error.Validation("conversation.audio_missing", "The recording is empty.");

    public static Error AudioLengthRequired() =>
        Error.Validation("conversation.audio_length_required", "Send the recording with its Content-Length.");

    public static Error AudioTooLarge() =>
        Error.Validation(
            "conversation.audio_too_large",
            $"The recording is larger than {ConversationAudio.MaxBytes / (1024 * 1024)} MB - record a shorter one.");

    public static Error AudioFormatNotSupported(string? contentType) =>
        Error.Validation(
            "conversation.audio_format",
            $"Recordings of type '{contentType ?? "unknown"}' are not supported.");

    public static Error AlreadyTranscribed() =>
        Error.Conflict("conversation.already_transcribed", "This conversation already has a transcript.");

    public static Error TranscriptionInProgress() =>
        Error.Conflict("conversation.processing", "This conversation's recording is already being transcribed.");

    public static Error LiveInProgress() =>
        Error.Conflict("conversation.live", "Someone is already transcribing this conversation live.");

    public static Error LiveTranscriptionFailed() =>
        Error.Unavailable("conversation.live_failed", "Live transcription stopped working. Try again in a moment.");

    public static Error TranscriptionUnavailable() =>
        Error.Unavailable("conversation.transcription_unavailable", "Transcription is not set up on this server.");
}

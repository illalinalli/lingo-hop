using LingoHop.Application.Friends.Dtos;

namespace LingoHop.Application.Conversations.Dtos;

/// <summary>A learner in a conversation.</summary>
public sealed record ConversationParticipantDto
{
    public required UserSummaryDto User { get; init; }

    public required bool IsOwner { get; init; }

    /// <summary>The transcript speaker matched to this learner, when known.</summary>
    public string? SpeakerLabel { get; init; }

    public required DateTimeOffset JoinedAtUtc { get; init; }
}

/// <summary>One stretch of speech in a transcript.</summary>
public sealed record TranscriptSegmentDto
{
    public required Guid Id { get; init; }

    /// <summary>Who spoke, as diarization labelled them: <c>Speaker 1</c>, <c>Speaker 2</c>…</summary>
    public required string SpeakerLabel { get; init; }

    public required string Text { get; init; }

    public required int StartMs { get; init; }

    public required int EndMs { get; init; }
}

/// <summary>A conversation in the learner's list, without its transcript.</summary>
public sealed record ConversationSummaryDto
{
    public required Guid Id { get; init; }

    public required Guid OwnerUserId { get; init; }

    /// <summary><c>Open</c>, <c>Processing</c>, <c>Live</c>, <c>Ready</c> or <c>Failed</c>.</summary>
    public required string Status { get; init; }

    public required DateTimeOffset CreatedAtUtc { get; init; }

    public required IReadOnlyList<ConversationParticipantDto> Participants { get; init; }
}

/// <summary>A conversation with its participants and its transcript in spoken order.</summary>
public sealed record ConversationDto
{
    public required Guid Id { get; init; }

    public required Guid OwnerUserId { get; init; }

    /// <inheritdoc cref="ConversationSummaryDto.Status"/>
    public required string Status { get; init; }

    public required DateTimeOffset CreatedAtUtc { get; init; }

    public required IReadOnlyList<ConversationParticipantDto> Participants { get; init; }

    public required IReadOnlyList<TranscriptSegmentDto> Segments { get; init; }
}

/// <summary>The utterance being spoken right now, as recognised so far; it can still change.</summary>
public sealed record LiveInterimDto
{
    /// <summary>Zero-based speaker number from diarization.</summary>
    public required int Speaker { get; init; }

    /// <summary><c>Speaker 1</c>, <c>Speaker 2</c>… - the label the transcript uses.</summary>
    public required string SpeakerLabel { get; init; }

    /// <summary>What was recognised so far; empty when nobody is speaking.</summary>
    public required string Text { get; init; }
}

/// <summary>A finished utterance of the live stream, already saved to the transcript.</summary>
public sealed record LiveUtteranceDto
{
    /// <summary>Id of the transcript segment it was saved as.</summary>
    public required Guid Id { get; init; }

    /// <inheritdoc cref="LiveInterimDto.Speaker"/>
    public required int Speaker { get; init; }

    /// <inheritdoc cref="LiveInterimDto.SpeakerLabel"/>
    public required string SpeakerLabel { get; init; }

    public required string Text { get; init; }

    public required int StartMs { get; init; }

    public required int EndMs { get; init; }
}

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

    /// <summary><c>Open</c>, <c>Processing</c>, <c>Ready</c> or <c>Failed</c>.</summary>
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

namespace LingoHop.Application.Tutoring.Dtos;

/// <summary>Whether the tutor can be used, and how much of today's time is left.</summary>
public sealed record TutorStatusDto
{
    public required bool IsAvailable { get; init; }

    /// <summary>The answers or the learner's words are test sentences, not real ones.</summary>
    public required bool HasTestParts { get; init; }

    public required int DailyLimitSeconds { get; init; }

    public required int RemainingTodaySeconds { get; init; }

    public required IReadOnlyList<string> Topics { get; init; }
}

/// <summary>A conversation in the learner's list, without what was said.</summary>
public sealed record TutorSessionSummaryDto
{
    public required Guid Id { get; init; }

    /// <summary><c>FreeTalk</c>, <c>DailyLife</c>, <c>Travel</c>, <c>Food</c> or <c>Work</c>.</summary>
    public required string Topic { get; init; }

    public required DateTimeOffset CreatedAtUtc { get; init; }

    public required DateTimeOffset LastTurnAtUtc { get; init; }
}

/// <summary>A conversation with everything that was said, oldest first.</summary>
public sealed record TutorSessionDto
{
    public required Guid Id { get; init; }

    /// <inheritdoc cref="TutorSessionSummaryDto.Topic"/>
    public required string Topic { get; init; }

    public required DateTimeOffset CreatedAtUtc { get; init; }

    public required DateTimeOffset LastTurnAtUtc { get; init; }

    public required IReadOnlyList<TutorTurnDto> Turns { get; init; }
}

public sealed record TutorTurnDto
{
    public required Guid Id { get; init; }

    /// <summary><c>Learner</c> or <c>Tutor</c>.</summary>
    public required string Speaker { get; init; }

    public required string Text { get; init; }

    /// <summary>The learner spoke over the tutor; the text is only what was heard.</summary>
    public required bool WasInterrupted { get; init; }

    public required DateTimeOffset SaidAtUtc { get; init; }

    /// <summary>Mistakes the tutor found in this turn. Only learner turns have any.</summary>
    public required IReadOnlyList<TutorCorrectionDto> Corrections { get; init; }
}

public sealed record TutorCorrectionDto
{
    public required string Original { get; init; }

    public required string Corrected { get; init; }

    /// <summary>Why, in simple English.</summary>
    public required string Explanation { get; init; }

    public string? ExplanationRussian { get; init; }
}

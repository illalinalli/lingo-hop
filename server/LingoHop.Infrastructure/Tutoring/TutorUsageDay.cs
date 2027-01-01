namespace LingoHop.Infrastructure.Tutoring;

/// <summary>What one learner used of the tutor on one day (UTC).</summary>
internal sealed class TutorUsageDay
{
    public Guid UserId { get; init; }

    public DateOnly Day { get; init; }

    /// <summary>Time talked.</summary>
    public int Seconds { get; init; }

    public long InputTokens { get; init; }

    public long OutputTokens { get; init; }
}

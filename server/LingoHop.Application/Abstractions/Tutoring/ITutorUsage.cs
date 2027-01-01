namespace LingoHop.Application.Abstractions.Tutoring;

/// <summary>
/// Counts the time talked with the tutor and refuses more past the daily limits. Time is what
/// costs: speech is paid by the minute. Kept apart from the conversations, so deleting one does
/// not give its minutes back.
/// </summary>
public interface ITutorUsage
{
    /// <summary>How long one learner can talk a day.</summary>
    TimeSpan LearnerDailyLimit { get; }

    /// <summary>
    /// Counts the next <paramref name="slice"/> of a conversation before it is used, unless it no
    /// longer fits a limit. Called again and again while talking, so a dropped connection costs
    /// at most one slice. Whole seconds; saved immediately.
    /// </summary>
    Task<TutorQuota> TryUseAsync(
        Guid userId,
        DateOnly day,
        TimeSpan slice,
        CancellationToken cancellationToken = default);

    /// <summary>Adds what the model billed. Saved immediately.</summary>
    Task RecordTokensAsync(
        Guid userId,
        DateOnly day,
        TutorTokens tokens,
        CancellationToken cancellationToken = default);

    /// <summary>How much longer the learner can talk on <paramref name="day"/>.</summary>
    Task<TimeSpan> GetRemainingAsync(Guid userId, DateOnly day, CancellationToken cancellationToken = default);
}

public enum TutorQuota
{
    /// <summary>The time was counted and can be used.</summary>
    Granted,

    /// <summary>This learner used up their time for the day.</summary>
    LearnerLimitReached,

    /// <summary>All learners together used up the app's time for the day.</summary>
    AppLimitReached,
}

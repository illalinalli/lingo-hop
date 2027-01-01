using System.ComponentModel.DataAnnotations;

namespace LingoHop.Infrastructure.Tutoring;

/// <summary>Bound from the <c>Tutor</c> configuration section.</summary>
public sealed class TutorOptions
{
    public const string SectionName = "Tutor";

    /// <summary>
    /// Uses a fake model, recognizer and voice, so the tutor can be developed without an account
    /// or costs. Refused outside Development.
    /// </summary>
    public bool UseFake { get; set; }

    /// <summary>Minutes one learner can talk a day.</summary>
    [Range(1, 1440)]
    public int LearnerDailyMinutes { get; set; } = 10;

    /// <summary>
    /// Minutes all learners together can talk a day - the cap on what the tutor can cost.
    /// </summary>
    [Range(1, 1_000_000)]
    public int AppDailyMinutes { get; set; } = 30;

    /// <summary>Everyone who can open the app may talk to the tutor.</summary>
    public bool OpenToEveryone { get; set; }

    /// <summary>Otherwise only these Telegram accounts may.</summary>
    public long[] AllowedTelegramIds { get; set; } = [];
}

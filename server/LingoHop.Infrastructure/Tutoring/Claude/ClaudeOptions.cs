using System.ComponentModel.DataAnnotations;

namespace LingoHop.Infrastructure.Tutoring.Claude;

/// <summary>Bound from the <c>Tutor:Claude</c> configuration section.</summary>
public sealed class ClaudeOptions
{
    public const string SectionName = "Tutor:Claude";

    /// <summary>
    /// Answers and corrects with Claude, which costs money for every turn. Its own switch: a saved
    /// key must not turn it on by itself.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>Secret. From a user-secret or the environment, never from a committed file.</summary>
    public string ApiKey { get; set; } = "";

    /// <summary>Changing the model can change the prices and which settings it accepts.</summary>
    [Required]
    public string Model { get; set; } = "claude-haiku-5-5";

    [Required]
    [Url]
    public string BaseUrl { get; set; } = "https://api.anthropic.com";

    public bool HasApiKey => !string.IsNullOrWhiteSpace(ApiKey);
}

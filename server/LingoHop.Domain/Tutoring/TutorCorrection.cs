using LingoHop.Domain.Common;

namespace LingoHop.Domain.Tutoring;

/// <summary>A mistake in what a learner said and how to say it better.</summary>
public sealed class TutorCorrection
{
    /// <summary>Longest text stored in any of the fields.</summary>
    public const int MaxTextLength = 1000;

    public TutorCorrection(string original, string corrected, string explanation, string? explanationRussian)
    {
        Original = RequireText(original);
        Corrected = RequireText(corrected);
        Explanation = RequireText(explanation);
        ExplanationRussian = string.IsNullOrWhiteSpace(explanationRussian) ? null : RequireText(explanationRussian);

        DomainException.Require(Original != Corrected, "A correction must change something.");
    }

    private TutorCorrection()
    {
        // EF Core materialisation.
        Original = null!;
        Corrected = null!;
        Explanation = null!;
    }

    /// <summary>What the learner said.</summary>
    public string Original { get; private set; }

    public string Corrected { get; private set; }

    /// <summary>Why, in simple English.</summary>
    public string Explanation { get; private set; }

    /// <summary>The same explanation in Russian, when the tutor gave one.</summary>
    public string? ExplanationRussian { get; private set; }

    private static string RequireText(string text)
    {
        DomainException.Require(!string.IsNullOrWhiteSpace(text), "A correction needs all of its texts.");
        DomainException.Require(
            text.Length <= MaxTextLength,
            $"A correction text is at most {MaxTextLength} characters.");
        return text.Trim();
    }
}

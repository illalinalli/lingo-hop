using LingoHop.Application.Tutoring.Dtos;
using LingoHop.Domain.Tutoring;

namespace LingoHop.Application.Tutoring;

/// <summary>Hand-written projections for the tutor feature.</summary>
internal static class TutorMapper
{
    public static TutorSessionSummaryDto ToSummaryDto(this TutorSession session) => new()
    {
        Id = session.Id,
        Topic = session.Topic.ToString(),
        CreatedAtUtc = session.CreatedAtUtc,
        LastTurnAtUtc = session.LastTurnAtUtc,
    };

    public static TutorSessionDto ToDto(this TutorSession session) => new()
    {
        Id = session.Id,
        Topic = session.Topic.ToString(),
        CreatedAtUtc = session.CreatedAtUtc,
        LastTurnAtUtc = session.LastTurnAtUtc,
        Turns = [.. session.Transcript.Select(ToDto)],
    };

    public static TutorTurnDto ToDto(this TutorTurn turn) => new()
    {
        Id = turn.Id,
        Speaker = turn.Speaker.ToString(),
        Text = turn.Text,
        WasInterrupted = turn.WasInterrupted,
        SaidAtUtc = turn.SaidAtUtc,
        Corrections = [.. turn.Corrections.Select(ToDto)],
    };

    public static TutorCorrectionDto ToDto(this TutorCorrection correction) => new()
    {
        Original = correction.Original,
        Corrected = correction.Corrected,
        Explanation = correction.Explanation,
        ExplanationRussian = correction.ExplanationRussian,
    };
}

using LingoHop.Domain.Common;

namespace LingoHop.Domain.Tutoring;

/// <summary>What the learner or the tutor said before the other one spoke. Text only: audio is never kept.</summary>
public sealed class TutorTurn : Entity
{
    private readonly List<TutorCorrection> _corrections = [];

    internal TutorTurn(
        Guid id,
        Guid sessionId,
        int position,
        TutorSpeaker speaker,
        string text,
        bool wasInterrupted,
        DateTimeOffset saidAtUtc)
        : base(id)
    {
        SessionId = sessionId;
        Position = position;
        Speaker = speaker;
        Text = text;
        WasInterrupted = wasInterrupted;
        SaidAtUtc = saidAtUtc;
    }

    private TutorTurn()
    {
        // EF Core materialisation.
        Text = null!;
    }

    public Guid SessionId { get; private set; }

    /// <summary>Zero-based place in the conversation.</summary>
    public int Position { get; private set; }

    public TutorSpeaker Speaker { get; private set; }

    public string Text { get; private set; }

    /// <summary>The learner spoke over the tutor; <see cref="Text"/> is only what was heard.</summary>
    public bool WasInterrupted { get; private set; }

    public DateTimeOffset SaidAtUtc { get; private set; }

    /// <summary>What the tutor corrected in this turn. Only learner turns have any.</summary>
    public IReadOnlyList<TutorCorrection> Corrections => _corrections;

    internal void Correct(IEnumerable<TutorCorrection> corrections) => _corrections.AddRange(corrections);
}

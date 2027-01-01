using LingoHop.Domain.Common;

namespace LingoHop.Domain.Tutoring;

/// <summary>
/// Aggregate root for one spoken conversation between a learner and the tutor. It can be left
/// and continued later. The two do not strictly alternate: a learner may go on speaking before
/// the tutor has said anything, or the tutor's answer may fail.
/// </summary>
public sealed class TutorSession : AggregateRoot
{
    /// <summary>Longest text stored for one turn - several minutes of speech.</summary>
    public const int MaxTurnLength = 4000;

    /// <summary>Most corrections on one turn: more would discourage rather than teach.</summary>
    public const int MaxCorrections = 3;

    /// <summary>Turns in one conversation, both sides together. After that the learner starts a new one.</summary>
    public const int MaxTurns = 500;

    private readonly List<TutorTurn> _turns = [];

    private TutorSession(Guid id, Guid ownerUserId, TutorTopic topic, DateTimeOffset nowUtc)
        : base(id)
    {
        DomainException.Require(ownerUserId != Guid.Empty, "A tutor conversation must have an owner.");
        DomainException.Require(Enum.IsDefined(topic), "Unknown tutor topic.");
        OwnerUserId = ownerUserId;
        Topic = topic;
        CreatedAtUtc = nowUtc;
        LastTurnAtUtc = nowUtc;
    }

    private TutorSession()
    {
        // EF Core materialisation.
    }

    public Guid OwnerUserId { get; private set; }

    public TutorTopic Topic { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset LastTurnAtUtc { get; private set; }

    /// <summary>The turns, in no particular order - see <see cref="Transcript"/>.</summary>
    public IReadOnlyList<TutorTurn> Turns => _turns;

    /// <summary>The turns in the order they were said.</summary>
    public IEnumerable<TutorTurn> Transcript => _turns.OrderBy(turn => turn.Position);

    /// <summary>Whether there is no room for another learner turn and its answer.</summary>
    public bool IsFull => _turns.Count + 2 > MaxTurns;

    /// <summary>A new conversation, in which nothing has been said yet.</summary>
    public static TutorSession Start(Guid ownerUserId, TutorTopic topic, DateTimeOffset nowUtc) =>
        new(Guid.CreateVersion7(), ownerUserId, topic, nowUtc);

    public bool IsOwnedBy(Guid userId) => OwnerUserId == userId;

    public TutorTurn AddLearnerTurn(string text, DateTimeOffset nowUtc)
    {
        DomainException.Require(!IsFull, "This conversation is full.");
        return Append(TutorSpeaker.Learner, text, wasInterrupted: false, nowUtc);
    }

    /// <param name="text">Only what the learner heard, so the tutor does not refer to words it never said.</param>
    /// <param name="wasInterrupted">Whether the learner spoke over the rest.</param>
    /// <param name="nowUtc">The current time.</param>
    public TutorTurn AddTutorTurn(string text, bool wasInterrupted, DateTimeOffset nowUtc)
    {
        DomainException.Require(_turns.Count < MaxTurns, "This conversation is full.");
        return Append(TutorSpeaker.Tutor, text, wasInterrupted, nowUtc);
    }

    /// <summary>
    /// Adds the corrections of one learner turn, once. They are worked out beside the spoken
    /// answer, so more turns may have followed by now.
    /// </summary>
    public void Correct(Guid turnId, IReadOnlyCollection<TutorCorrection> corrections)
    {
        var turn = _turns.Find(candidate => candidate.Id == turnId);
        DomainException.Require(turn?.Speaker == TutorSpeaker.Learner, "Only a learner's turn can be corrected.");
        DomainException.Require(turn!.Corrections.Count == 0, "This turn is already corrected.");
        DomainException.Require(
            corrections.Count <= MaxCorrections,
            $"A turn gets at most {MaxCorrections} corrections.");

        turn.Correct(corrections);
    }

    private TutorTurn Append(TutorSpeaker speaker, string text, bool wasInterrupted, DateTimeOffset nowUtc)
    {
        DomainException.Require(!string.IsNullOrWhiteSpace(text), "A turn needs text.");
        text = text.Trim();
        DomainException.Require(text.Length <= MaxTurnLength, $"A turn is at most {MaxTurnLength} characters.");

        var turn = new TutorTurn(
            Guid.CreateVersion7(), Id, _turns.Count, speaker, text, wasInterrupted, nowUtc);
        _turns.Add(turn);
        LastTurnAtUtc = nowUtc;
        return turn;
    }
}

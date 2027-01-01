using System.Collections.Concurrent;

namespace LingoHop.Application.Tutoring;

/// <summary>
/// Learners who are talking to the tutor right now, in this process: one conversation each, so
/// a second tab does not pay for speech twice. In memory: like
/// <c>ActiveTranscriptionRegistry</c> it assumes the API runs as a single instance.
/// </summary>
public sealed class ActiveTutorTalks
{
    private readonly ConcurrentDictionary<Guid, byte> _active = new();

    /// <summary>Claims the learner; <c>false</c> when they are already talking.</summary>
    public bool TryClaim(Guid userId) => _active.TryAdd(userId, 0);

    public void Release(Guid userId) => _active.TryRemove(userId, out _);
}

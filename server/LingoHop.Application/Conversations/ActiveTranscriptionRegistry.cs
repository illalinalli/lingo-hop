using System.Collections.Concurrent;

namespace LingoHop.Application.Conversations;

/// <summary>
/// Which conversations are being transcribed right now, in this process - from an uploaded
/// recording or live. A session whose stored status says <c>Processing</c> or <c>Live</c> but
/// that is not listed here was interrupted (typically by a server restart) and can be picked
/// up again.
/// <para>
/// Kept in memory, so it assumes the API runs as a single instance - as it does behind nginx.
/// More instances would need this in a shared store.
/// </para>
/// </summary>
public sealed class ActiveTranscriptionRegistry
{
    private readonly ConcurrentDictionary<Guid, byte> _active = new();

    /// <summary>Claims the session; <c>false</c> when it is already being transcribed.</summary>
    public bool TryClaim(Guid sessionId) => _active.TryAdd(sessionId, 0);

    public void Release(Guid sessionId) => _active.TryRemove(sessionId, out _);
}

using System.Collections.Concurrent;

namespace LingoHop.Application.Conversations;

/// <summary>
/// Which conversations are being streamed for live transcription right now, in this process.
/// A session whose stored status says <c>Live</c> but that is not listed here lost its stream
/// (the connection dropped or the server restarted) and can be picked up again.
/// <para>
/// Kept in memory, so it assumes the API runs as a single instance - as it does behind nginx.
/// More instances would need this in a shared store.
/// </para>
/// </summary>
public sealed class LiveConversationRegistry
{
    private readonly ConcurrentDictionary<Guid, byte> _live = new();

    /// <summary>Marks the session live; <c>false</c> when someone already streams it.</summary>
    public bool TryClaim(Guid sessionId) => _live.TryAdd(sessionId, 0);

    public void Release(Guid sessionId) => _live.TryRemove(sessionId, out _);
}

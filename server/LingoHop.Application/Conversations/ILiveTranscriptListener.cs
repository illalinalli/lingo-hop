using LingoHop.Application.Conversations.Dtos;

namespace LingoHop.Application.Conversations;

/// <summary>
/// Whoever streams a conversation live and wants to see what is recognised. Implementations
/// must not throw: the listener going away must not stop the transcript from being saved.
/// </summary>
public interface ILiveTranscriptListener
{
    /// <summary>The utterance in progress changed.</summary>
    Task InterimAsync(LiveInterimDto interim);

    /// <summary>An utterance was finished and saved to the transcript.</summary>
    Task FinalAsync(LiveUtteranceDto utterance);
}

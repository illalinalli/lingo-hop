namespace LingoHop.Domain.Conversations;

/// <summary>A piece of a transcript handed to <see cref="ConversationSession.CompleteTranscription"/>.</summary>
public sealed record TranscriptLine(string SpeakerLabel, string Text, int StartMs, int EndMs);

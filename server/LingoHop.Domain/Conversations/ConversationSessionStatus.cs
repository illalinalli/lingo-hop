namespace LingoHop.Domain.Conversations;

/// <summary>Lifecycle of a conversation practice session.</summary>
public enum ConversationSessionStatus
{
    /// <summary>Created; waiting for the recording to be uploaded.</summary>
    Open = 0,

    /// <summary>The recording was received and is being transcribed.</summary>
    Processing = 1,

    /// <summary>The transcript is available.</summary>
    Ready = 2,

    /// <summary>Transcription did not succeed. Uploading again retries it.</summary>
    Failed = 3,

    /// <summary>
    /// Someone is streaming the conversation for live transcription; final utterances are
    /// added to the transcript as they are spoken.
    /// </summary>
    Live = 4,
}

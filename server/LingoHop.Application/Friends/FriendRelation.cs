namespace LingoHop.Application.Friends;

/// <summary>How another learner relates to the viewer - drives the button shown next to them.</summary>
public enum FriendRelation
{
    /// <summary>Nothing between them: the viewer can send a request.</summary>
    None,

    /// <summary>Already friends.</summary>
    Friend,

    /// <summary>The viewer asked and is waiting (a declined request looks the same to them).</summary>
    RequestSent,

    /// <summary>The other learner asked the viewer, who has not answered yet.</summary>
    RequestReceived,
}

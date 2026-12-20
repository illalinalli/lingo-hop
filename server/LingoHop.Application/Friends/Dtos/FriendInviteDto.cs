namespace LingoHop.Application.Friends.Dtos;

/// <summary>The current learner's personal invite link.</summary>
public sealed record FriendInviteDto
{
    /// <summary>Opens the mini app with <see cref="StartParam"/>, e.g. <c>https://t.me/bot/app?startapp=friend_…</c>.</summary>
    public required string Url { get; init; }

    public required string StartParam { get; init; }
}

namespace LingoHop.Application.Friends.Dtos;

/// <summary>An accepted friend.</summary>
public sealed record FriendDto
{
    public required Guid FriendshipId { get; init; }

    public required UserSummaryDto User { get; init; }

    /// <summary>When the friendship was first requested.</summary>
    public required DateTimeOffset CreatedAtUtc { get; init; }
}

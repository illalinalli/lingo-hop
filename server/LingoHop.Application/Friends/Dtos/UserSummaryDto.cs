namespace LingoHop.Application.Friends.Dtos;

/// <summary>Another learner as shown in search results and friend lists.</summary>
public sealed record UserSummaryDto
{
    public required Guid Id { get; init; }

    public required string DisplayName { get; init; }

    public required string FirstName { get; init; }

    public string? LastName { get; init; }

    public string? Username { get; init; }
}

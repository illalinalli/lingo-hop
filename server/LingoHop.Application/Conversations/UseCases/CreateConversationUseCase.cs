using LingoHop.Application.Abstractions;
using LingoHop.Application.Common;
using LingoHop.Application.Conversations.Dtos;
using LingoHop.Domain.Conversations;
using LingoHop.Domain.Friends;
using LingoHop.Domain.Users;

namespace LingoHop.Application.Conversations.UseCases;

/// <param name="ParticipantIds">The friends to talk with: 1 to 3 learners, the caller not included.</param>
public sealed record CreateConversationCommand(IReadOnlyList<Guid> ParticipantIds);

/// <summary>Opens a conversation practice between the caller and some of their friends.</summary>
public sealed class CreateConversationUseCase(
    ICurrentLearner currentLearner,
    IUserRepository users,
    IFriendshipRepository friendships,
    IConversationSessionRepository conversations,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public async Task<Result<ConversationDto>> ExecuteAsync(
        CreateConversationCommand command,
        CancellationToken cancellationToken = default)
    {
        var owner = await currentLearner.GetAsync(cancellationToken);
        var invited = command.ParticipantIds ?? [];

        if (invited.Count is < ConversationSession.MinInvitedParticipants or > ConversationSession.MaxInvitedParticipants)
        {
            return ConversationErrors.ParticipantCount();
        }

        if (invited.Distinct().Count() != invited.Count)
        {
            return ConversationErrors.DuplicateParticipant();
        }

        if (invited.Contains(owner.Id))
        {
            return ConversationErrors.CannotInviteSelf();
        }

        // Only accepted friends: a pending or declined request does not count.
        var friendIds = (await friendships.ListInvolvingAsync(owner.Id, cancellationToken))
            .Where(friendship => friendship.IsAccepted)
            .Select(friendship => friendship.OtherThan(owner.Id))
            .ToHashSet();

        var stranger = invited.FirstOrDefault(userId => !friendIds.Contains(userId));
        if (stranger != Guid.Empty)
        {
            return ConversationErrors.NotAFriend(stranger);
        }

        var session = ConversationSession.Start(owner.Id, invited, clock.UtcNow);
        conversations.Add(session);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var people = (await users.ListByIdsAsync([.. session.Participants.Select(p => p.UserId)], cancellationToken))
            .ToDictionary(user => user.Id);

        return session.ToDto(people);
    }
}

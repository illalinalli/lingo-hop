using LingoHop.Application.Friends.Dtos;
using LingoHop.Application.Friends.UseCases;
using Microsoft.AspNetCore.Mvc;

namespace LingoHop.Api.Controllers;

/// <summary>Friends of the current learner, the requests between them, and invite links.</summary>
[Route("api/friends")]
[Tags("Friends")]
public sealed class FriendsController(
    GetFriendsUseCase getFriends,
    SendFriendRequestUseCase sendRequest,
    AcceptFriendRequestUseCase acceptRequest,
    DeclineFriendRequestUseCase declineRequest,
    RemoveFriendUseCase removeFriend,
    GetFriendInviteUseCase getInvite,
    RegenerateFriendInviteUseCase regenerateInvite,
    AcceptFriendInviteUseCase acceptInvite) : ApiControllerBase
{
    /// <summary>Friends, plus incoming and outgoing requests still waiting for an answer.</summary>
    [HttpGet]
    [ProducesResponseType<FriendsOverviewDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<FriendsOverviewDto>> Get(CancellationToken cancellationToken) =>
        Respond(await getFriends.ExecuteAsync(cancellationToken));

    /// <summary>
    /// Sends a friend request. If that learner already asked the caller, they become friends
    /// instead - check <c>relation</c> in the response. A 409 also covers two requests between
    /// the same pair racing each other.
    /// </summary>
    [HttpPost("requests")]
    [ProducesResponseType<UserSearchResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserSearchResultDto>> SendRequest(
        SendFriendRequestCommand command,
        CancellationToken cancellationToken) =>
        Respond(await sendRequest.ExecuteAsync(command, cancellationToken));

    /// <summary>Accepts a friend request sent to the caller.</summary>
    [HttpPost("requests/{requestId:guid}/accept")]
    [ProducesResponseType<FriendDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FriendDto>> AcceptRequest(Guid requestId, CancellationToken cancellationToken) =>
        Respond(await acceptRequest.ExecuteAsync(requestId, cancellationToken));

    /// <summary>Declines a friend request sent to the caller. The sender is not told.</summary>
    [HttpPost("requests/{requestId:guid}/decline")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> DeclineRequest(Guid requestId, CancellationToken cancellationToken) =>
        RespondNoContent(await declineRequest.ExecuteAsync(requestId, cancellationToken));

    /// <summary>Removes a friend. Either side can send a new request afterwards.</summary>
    [HttpDelete("{userId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Remove(Guid userId, CancellationToken cancellationToken) =>
        RespondNoContent(await removeFriend.ExecuteAsync(userId, cancellationToken));

    /// <summary>
    /// The caller's "Invite to LingoHop" link: the mini app with <c>startapp=friend_&lt;invite code&gt;</c>.
    /// The random invite code is created on the first call.
    /// </summary>
    [HttpGet("invite")]
    [ProducesResponseType<FriendInviteDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FriendInviteDto>> GetInvite(CancellationToken cancellationToken) =>
        Respond(await getInvite.ExecuteAsync(cancellationToken));

    /// <summary>Replaces the caller's invite code. Every link shared before stops working.</summary>
    [HttpPost("invite/regenerate")]
    [ProducesResponseType<FriendInviteDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FriendInviteDto>> RegenerateInvite(CancellationToken cancellationToken) =>
        Respond(await regenerateInvite.ExecuteAsync(cancellationToken));

    /// <summary>
    /// Makes the caller friends with whoever shared the invite link the mini app was opened from.
    /// The invite code comes from the signed <c>start_param</c> of the launch payload, not the body.
    /// </summary>
    [HttpPost("invite/accept")]
    [ProducesResponseType<FriendDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FriendDto>> AcceptInvite(CancellationToken cancellationToken) =>
        Respond(await acceptInvite.ExecuteAsync(cancellationToken));
}

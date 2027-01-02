using LingoHop.Application.Friends.Dtos;
using LingoHop.Application.Friends.UseCases;
using LingoHop.Application.Users.Dtos;
using LingoHop.Application.Users.UseCases;
using Microsoft.AspNetCore.Mvc;

namespace LingoHop.Api.Controllers;

/// <summary>The learner behind the current Telegram launch payload.</summary>
[Route("api/users")]
[Tags("Users")]
public sealed class UsersController(
    GetLearnerProfileUseCase getLearnerProfile,
    UpdateDailyGoalUseCase updateDailyGoal,
    UpdateEnglishLevelUseCase updateEnglishLevel,
    SearchUsersUseCase searchUsers) : ApiControllerBase
{
    /// <summary>
    /// Finds other learners by @username, Telegram id, or first/last name. Needs at least
    /// 3 characters in <c>q</c> (a leading <c>@</c> is ignored), returns at most 20 people and
    /// never the caller.
    /// </summary>
    [HttpGet("search")]
    [ProducesResponseType<IReadOnlyList<UserSearchResultDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<UserSearchResultDto>>> Search(
        [FromQuery] string? q,
        CancellationToken cancellationToken) =>
        Respond(await searchUsers.ExecuteAsync(q, cancellationToken));

    /// <summary>
    /// Returns the current learner, registering them on the first launch of the mini app.
    /// This is the call the client makes on start-up.
    /// </summary>
    [HttpGet("me")]
    [ProducesResponseType<LearnerProfileDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<LearnerProfileDto>> GetMe(CancellationToken cancellationToken) =>
        Respond(await getLearnerProfile.ExecuteAsync(cancellationToken));

    /// <summary>Changes how many cards a day count as the daily goal.</summary>
    [HttpPut("me/daily-goal")]
    [ProducesResponseType<LearnerProfileDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<LearnerProfileDto>> UpdateDailyGoal(
        UpdateDailyGoalCommand command,
        CancellationToken cancellationToken) =>
        Respond(await updateDailyGoal.ExecuteAsync(command, cancellationToken));

    /// <summary>Changes the English level the tutor speaks at, <c>A1</c> to <c>C2</c>.</summary>
    [HttpPut("me/english-level")]
    [ProducesResponseType<LearnerProfileDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<LearnerProfileDto>> UpdateEnglishLevel(
        UpdateEnglishLevelCommand command,
        CancellationToken cancellationToken) =>
        Respond(await updateEnglishLevel.ExecuteAsync(command, cancellationToken));
}

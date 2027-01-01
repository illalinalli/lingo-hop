using LingoHop.Application.Tutoring.Dtos;
using LingoHop.Application.Tutoring.UseCases;
using Microsoft.AspNetCore.Mvc;

namespace LingoHop.Api.Controllers;

/// <summary>
/// Spoken English practice with an AI tutor: today's time, and the conversations kept as text.
/// Talking itself needs a live connection: see <see cref="Hubs.TutorTalkHub"/>.
/// </summary>
[Route("api/tutor")]
[Tags("Tutor")]
public sealed class TutorController(
    GetTutorStatusUseCase getStatus,
    ListTutorSessionsUseCase listSessions,
    StartTutorSessionUseCase startSession,
    GetTutorSessionUseCase getSession,
    DeleteTutorSessionUseCase deleteSession) : ApiControllerBase
{
    /// <summary>Whether the tutor is available, and how long the caller can still talk today (UTC).</summary>
    [HttpGet]
    [ProducesResponseType<TutorStatusDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TutorStatusDto>> GetStatus(CancellationToken cancellationToken) =>
        Respond(await getStatus.ExecuteAsync(cancellationToken));

    /// <summary>The caller's 50 latest conversations, most recently used first, without what was said.</summary>
    [HttpGet("sessions")]
    [ProducesResponseType<IReadOnlyList<TutorSessionSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TutorSessionSummaryDto>>> List(CancellationToken cancellationToken) =>
        Respond(await listSessions.ExecuteAsync(cancellationToken));

    /// <summary>Creates a conversation on a topic, still empty: the tutor opens it when the caller connects to talk.</summary>
    [HttpPost("sessions")]
    [ProducesResponseType<TutorSessionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TutorSessionDto>> Start(
        StartTutorSessionCommand command,
        CancellationToken cancellationToken) =>
        Respond(await startSession.ExecuteAsync(command, cancellationToken));

    /// <summary>What was said in a conversation, with corrections. Its owner only - 404 for anyone else.</summary>
    [HttpGet("sessions/{sessionId:guid}")]
    [ProducesResponseType<TutorSessionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TutorSessionDto>> Get(Guid sessionId, CancellationToken cancellationToken) =>
        Respond(await getSession.ExecuteAsync(sessionId, cancellationToken));

    /// <summary>Deletes a conversation for good. Does not give today's time back.</summary>
    [HttpDelete("sessions/{sessionId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Delete(Guid sessionId, CancellationToken cancellationToken) =>
        RespondNoContent(await deleteSession.ExecuteAsync(sessionId, cancellationToken));
}

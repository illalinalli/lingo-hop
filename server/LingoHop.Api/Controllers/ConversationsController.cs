using LingoHop.Application.Conversations;
using LingoHop.Application.Conversations.Dtos;
using LingoHop.Application.Conversations.UseCases;
using Microsoft.AspNetCore.Mvc;

namespace LingoHop.Api.Controllers;

/// <summary>
/// Conversation practice: a recorded talk between friends, transcribed and split by speaker.
/// </summary>
[Route("api/conversations")]
[Tags("Conversations")]
public sealed class ConversationsController(
    CreateConversationUseCase createConversation,
    ListConversationsUseCase listConversations,
    GetConversationUseCase getConversation,
    UploadConversationAudioUseCase uploadAudio) : ApiControllerBase
{
    /// <summary>Every conversation the caller takes part in, newest first, without transcripts.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ConversationSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ConversationSummaryDto>>> List(CancellationToken cancellationToken) =>
        Respond(await listConversations.ExecuteAsync(cancellationToken));

    /// <summary>
    /// Opens a conversation between the caller and 1 to 3 of their accepted friends.
    /// The caller becomes its owner and first participant.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<ConversationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ConversationDto>> Create(
        CreateConversationCommand command,
        CancellationToken cancellationToken) =>
        Respond(await createConversation.ExecuteAsync(command, cancellationToken));

    /// <summary>A conversation with its participants and transcript. Participants only - 404 for anyone else.</summary>
    [HttpGet("{sessionId:guid}")]
    [ProducesResponseType<ConversationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ConversationDto>> Get(Guid sessionId, CancellationToken cancellationToken) =>
        Respond(await getConversation.ExecuteAsync(sessionId, cancellationToken));

    /// <summary>
    /// Transcribes the conversation's recording. Send the audio itself as the request body
    /// (not a form), with its type in <c>Content-Type</c> - e.g. <c>audio/webm</c>, <c>audio/mp4</c>,
    /// <c>audio/ogg</c> - and at most 25 MB. The answer comes once transcription has finished:
    /// <c>status</c> is <c>Ready</c> with the transcript, or <c>Failed</c>, and then uploading again retries.
    /// The recording is streamed through and never stored.
    /// </summary>
    [HttpPost("{sessionId:guid}/audio")]
    [RequestSizeLimit(ConversationAudio.MaxBytes)]
    [ProducesResponseType<ConversationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ConversationDto>> UploadAudio(Guid sessionId, CancellationToken cancellationToken) =>
        Respond(await uploadAudio.ExecuteAsync(
            sessionId,
            new UploadConversationAudioCommand(Request.Body, Request.ContentType, Request.ContentLength),
            cancellationToken));
}

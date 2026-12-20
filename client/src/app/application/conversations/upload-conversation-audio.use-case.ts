import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Conversation, MAX_RECORDING_BYTES } from '../../domain/models/conversation.model';
import { ConversationRepository } from '../../domain/ports/conversation.repository';

/** Thrown before uploading a recording the API would refuse anyway. */
export class RecordingTooLargeError extends Error {
  constructor() {
    super('The recording is larger than 25 MB.');
  }
}

/**
 * Sends a recording for transcription and waits for the outcome. The session comes back
 * `Ready` with its transcript, or `Failed` - then the same recording can be sent again.
 */
@Injectable({ providedIn: 'root' })
export class UploadConversationAudioUseCase {
  private readonly conversations = inject(ConversationRepository);

  execute(sessionId: string, recording: Blob): Promise<Conversation> {
    if (recording.size > MAX_RECORDING_BYTES) {
      return Promise.reject(new RecordingTooLargeError());
    }

    return firstValueFrom(this.conversations.uploadAudio(sessionId, recording));
  }
}

import { Observable } from 'rxjs';
import { Conversation, ConversationSummary } from '../models/conversation.model';

/** Port for conversation practice sessions. */
export abstract class ConversationRepository {
  /** Conversations the learner takes part in, newest first. */
  abstract list(): Observable<readonly ConversationSummary[]>;

  abstract get(sessionId: string): Observable<Conversation>;

  /** Opens a conversation with 1 to 3 friends; the learner becomes its owner. */
  abstract create(participantIds: readonly string[]): Observable<Conversation>;

  /**
   * Sends the recording and waits for the transcript. Resolves with the session as it ended:
   * `Ready`, or `Failed` (upload again to retry).
   */
  abstract uploadAudio(sessionId: string, recording: Blob): Observable<Conversation>;
}

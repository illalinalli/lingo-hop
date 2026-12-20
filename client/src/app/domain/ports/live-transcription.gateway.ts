import { LiveInterim, LiveUtterance } from '../models/conversation.model';

/** What a live transcription reports while it runs. */
export interface LiveTranscriptionHandlers {
  /** The utterance in progress changed. */
  interim(interim: LiveInterim): void;
  /** An utterance was finished and saved to the transcript. */
  final(utterance: LiveUtterance): void;
}

/** One open live transcription. */
export interface LiveTranscriptionSession {
  /**
   * Settles when the transcription is over: resolves once the server has saved the last words
   * after {@link finish}, rejects with a {@link LiveTranscriptionError} when it was refused or broke.
   */
  readonly result: Promise<void>;

  /** Sends a chunk of 16 kHz, 16-bit little-endian mono PCM. */
  send(chunk: Uint8Array): void;

  /** No more audio; waits (at most `timeoutMs`) for the last words to be saved, then disconnects. */
  finish(timeoutMs: number): Promise<void>;

  /** Disconnects at once. */
  abort(): void;
}

/** A failure worth showing to the learner as it is. */
export class LiveTranscriptionError extends Error {}

/** Port for transcribing a conversation while it is spoken. */
export abstract class LiveTranscriptionGateway {
  /** Connects to the conversation's live stream; participants only. */
  abstract open(
    sessionId: string,
    handlers: LiveTranscriptionHandlers,
  ): Promise<LiveTranscriptionSession>;
}

import { TutorCorrection, TutorPhase, TutorTurn } from '../models/tutor.model';

/** Audio of the tutor's voice: 24 kHz, 16-bit little-endian PCM, mono. */
export const TUTOR_VOICE_SAMPLE_RATE = 24_000;

/** What a live conversation reports while it runs. Answers are told apart by a number. */
export interface TutorTalkHandlers {
  phase(phase: TutorPhase, reply: number): void;
  /** What the learner is saying, as recognised so far. */
  hearing(text: string): void;
  /** A turn of either side was saved. */
  turn(turn: TutorTurn): void;
  /** A sentence begins; the audio that follows belongs to it. */
  sentence(reply: number, text: string): void;
  audio(reply: number, pcm: Uint8Array): void;
  /** No more audio follows for this answer. */
  replyEnded(reply: number): void;
  /** The learner spoke: stop playing at once, and report how far it got. */
  interrupted(reply: number): void;
  corrections(turnId: string, corrections: readonly TutorCorrection[]): void;
  timeLeft(seconds: number): void;
  notice(message: string): void;
}

/** How much of an answer has really been heard. */
export interface TutorPlayback {
  readonly reply: number;
  readonly playedMs: number;
  /** Nothing more of it will be played. Before its end, this interrupts the tutor. */
  readonly isOver: boolean;
}

export interface TutorTalkConnection {
  /** Settles when the conversation is over; rejects with a {@link TutorTalkError} if it broke. */
  readonly result: Promise<void>;

  /** Sends a chunk of 16 kHz, 16-bit little-endian mono PCM. */
  sendAudio(chunk: Uint8Array): void;
  sendPlayback(playback: TutorPlayback): void;

  /** Ends the conversation; waits (at most `timeoutMs`) until the last words are saved. */
  finish(timeoutMs: number): Promise<void>;

  /** Disconnects at once. */
  abort(): void;
}

/** A failure worth showing to the learner as it is. */
export class TutorTalkError extends Error {}

/** Port for talking with the tutor by voice. */
export abstract class TutorTalkGateway {
  abstract open(sessionId: string, handlers: TutorTalkHandlers): Promise<TutorTalkConnection>;
}

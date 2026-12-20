import { UserSummary } from './friend.model';

/**
 * Where a conversation practice stands. `Failed` can be retried by uploading again; `Live`
 * means someone is transcribing it live right now.
 */
export type ConversationStatus = 'Open' | 'Processing' | 'Live' | 'Ready' | 'Failed';

export interface ConversationParticipant {
  readonly user: UserSummary;
  readonly isOwner: boolean;
  /** The transcript speaker matched to this learner, when known. */
  readonly speakerLabel?: string;
  readonly joinedAtUtc: Date;
}

/** One stretch of speech by one speaker; times are offsets into the recording. */
export interface TranscriptSegment {
  readonly id: string;
  readonly speakerLabel: string;
  readonly text: string;
  readonly startMs: number;
  readonly endMs: number;
}

/** A conversation as listed, without its transcript. */
export interface ConversationSummary {
  readonly id: string;
  readonly ownerUserId: string;
  readonly status: ConversationStatus;
  readonly createdAtUtc: Date;
  /** Owner first. */
  readonly participants: readonly ConversationParticipant[];
}

export interface Conversation extends ConversationSummary {
  /** In spoken order. */
  readonly segments: readonly TranscriptSegment[];
}

/** Consecutive segments by the same speaker, shown as one block. */
export interface SpeakerTurn {
  readonly speakerLabel: string;
  readonly startMs: number;
  readonly endMs: number;
  readonly lines: readonly string[];
}

/** Friends the owner can pick, on top of themselves. Mirrors the API's rule. */
export const MIN_INVITED_FRIENDS = 1;
export const MAX_INVITED_FRIENDS = 3;

/** The API refuses recordings larger than this: 25 MB. */
export const MAX_RECORDING_BYTES = 25 * 1024 * 1024;

/** A recording can be sent before the first one, and again after a failure. */
export function canAcceptRecording(status: ConversationStatus): boolean {
  return status === 'Open' || status === 'Failed';
}

/**
 * Live transcription can start before anything was recorded, after a failed upload, and to
 * pick up a live stream that was cut off (the API refuses while someone else is streaming).
 */
export function canGoLive(status: ConversationStatus): boolean {
  return canAcceptRecording(status) || status === 'Live';
}

/** The utterance being spoken in a live conversation, as recognised so far. */
export interface LiveInterim {
  readonly speaker: number;
  readonly speakerLabel: string;
  /** Empty when nobody is speaking. */
  readonly text: string;
}

/** A finished utterance of a live conversation, already saved to the transcript. */
export interface LiveUtterance extends TranscriptSegment {
  readonly speaker: number;
}

/** Merges back-to-back segments by the same speaker into turns, keeping spoken order. */
export function groupBySpeaker(segments: readonly TranscriptSegment[]): SpeakerTurn[] {
  const turns: { speakerLabel: string; startMs: number; endMs: number; lines: string[] }[] = [];

  for (const segment of segments) {
    const last = turns.at(-1);
    if (last && last.speakerLabel === segment.speakerLabel) {
      last.lines.push(segment.text);
      last.endMs = Math.max(last.endMs, segment.endMs);
    } else {
      turns.push({
        speakerLabel: segment.speakerLabel,
        startMs: segment.startMs,
        endMs: segment.endMs,
        lines: [segment.text],
      });
    }
  }

  return turns;
}

/** Distinct speaker labels in order of first appearance - drives the speaker colours. */
export function speakersOf(segments: readonly TranscriptSegment[]): string[] {
  return [...new Set(segments.map((segment) => segment.speakerLabel))];
}

/** `m:ss`, or `h:mm:ss` past an hour. */
export function formatDuration(ms: number): string {
  const totalSeconds = Math.max(0, Math.floor(ms / 1000));
  const hours = Math.floor(totalSeconds / 3600);
  const minutes = Math.floor((totalSeconds % 3600) / 60);
  const seconds = String(totalSeconds % 60).padStart(2, '0');
  return hours > 0 ? `${hours}:${String(minutes).padStart(2, '0')}:${seconds}` : `${minutes}:${seconds}`;
}

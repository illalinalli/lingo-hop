/** What a conversation with the tutor can be about, as the API names it. */
export type TutorTopic = 'FreeTalk' | 'DailyLife' | 'Travel' | 'Food' | 'Work';

/** What the tutor is doing right now. */
export type TutorPhase = 'Listening' | 'Thinking' | 'Speaking';

export interface TutorStatus {
  readonly isAvailable: boolean;
  /** Some answers or heard words are test sentences, which the learner should know. */
  readonly hasTestParts: boolean;
  readonly dailyLimitSeconds: number;
  readonly remainingTodaySeconds: number;
  readonly topics: readonly TutorTopic[];
}

export interface TutorSessionSummary {
  readonly id: string;
  readonly topic: TutorTopic;
  readonly lastTurnAtUtc: Date;
}

export interface TutorSession extends TutorSessionSummary {
  readonly turns: readonly TutorTurn[];
}

export interface TutorTurn {
  readonly id: string;
  readonly speaker: 'Learner' | 'Tutor';
  /** For a tutor turn: only what was heard. */
  readonly text: string;
  /** The tutor did not get to the end of its answer. */
  readonly wasInterrupted: boolean;
  readonly corrections: readonly TutorCorrection[];
}

export interface TutorCorrection {
  readonly original: string;
  readonly corrected: string;
  readonly explanation: string;
  readonly explanationRussian?: string;
}

export const TOPIC_LABELS: Record<TutorTopic, { icon: string; label: string }> = {
  FreeTalk: { icon: '💬', label: 'Free talk' },
  DailyLife: { icon: '☀️', label: 'Daily life' },
  Travel: { icon: '✈️', label: 'Travel' },
  Food: { icon: '🍕', label: 'Food' },
  Work: { icon: '💼', label: 'Work and study' },
};

/** "14 min", or "40 sec" in the last minute. */
export function formatTimeLeft(seconds: number): string {
  return seconds >= 60 ? `${Math.floor(seconds / 60)} min` : `${Math.max(0, seconds)} sec`;
}

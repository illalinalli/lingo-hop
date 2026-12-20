/**
 * What the people talking should do right now:
 * - `speak`: the floor is free, the next person can start;
 * - `talking`: someone is speaking;
 * - `wait`: a turn just ended - hold on a moment before answering.
 */
export type TurnPhase = 'speak' | 'talking' | 'wait';

/**
 * Silence that ends a turn. Shorter than a breath between sentences would end turns
 * mid-thought; longer makes the whole exchange feel sluggish.
 */
export const END_OF_TURN_MS = 450;

/**
 * How long to hold the next speaker back once a turn has ended. Together with
 * END_OF_TURN_MS this leaves close to a second of silence between turns: Deepgram then
 * starts a new utterance at every turn, where answers given back to back merge into one
 * utterance and get a single speaker.
 */
export const WAIT_MS = 550;

/** Speech this long starts a turn; anything shorter is a click or a bump. */
const SPEECH_ONSET_MS = 120;

/** Level above the noise floor that counts as speech: a ratio, plus an absolute minimum. */
const SPEECH_RATIO = 2.8;
const SPEECH_MIN_LEVEL = 0.006;

/** How fast the noise floor follows the room getting louder (per sample, 0..1). */
const NOISE_FLOOR_RISE = 0.002;

/**
 * Turns the microphone level into a turn-taking cue. Pure: fed with `(level, now)`
 * samples, so it can be tested without a microphone or a clock.
 *
 * Speech is "clearly louder than the room": the noise floor follows the quietest level
 * right away and creeps up slowly, so it adapts to a noisy cafe without treating a voice
 * as the new silence.
 */
export class TurnCue {
  private phaseValue: TurnPhase = 'speak';
  private noiseFloor = Number.POSITIVE_INFINITY;
  private speechSince: number | undefined;
  private lastSpeechAt = 0;
  private waitUntil = 0;

  get phase(): TurnPhase {
    return this.phaseValue;
  }

  /** Milliseconds of `wait` left, for a countdown; 0 outside `wait`. */
  waitLeftMs(now: number): number {
    return this.phaseValue === 'wait' ? Math.max(0, this.waitUntil - now) : 0;
  }

  /**
   * Feeds one level sample (RMS of the signal, 0..1) taken at `now` (ms).
   * Returns the phase after it.
   */
  update(level: number, now: number): TurnPhase {
    const isSpeech = this.isSpeech(level);

    if (isSpeech) {
      this.speechSince ??= now;
      this.lastSpeechAt = now;
    } else {
      this.speechSince = undefined;
    }

    const speakingLongEnough = this.speechSince !== undefined && now - this.speechSince >= SPEECH_ONSET_MS;

    switch (this.phaseValue) {
      case 'speak':
        if (speakingLongEnough) {
          this.phaseValue = 'talking';
        }
        break;

      case 'talking':
        if (now - this.lastSpeechAt >= END_OF_TURN_MS) {
          this.phaseValue = 'wait';
          this.waitUntil = now + WAIT_MS;
        }
        break;

      case 'wait':
        if (speakingLongEnough) {
          // Someone did not wait - the same person going on, or an answer too soon.
          this.phaseValue = 'talking';
        } else if (now >= this.waitUntil) {
          this.phaseValue = 'speak';
        }
        break;
    }

    return this.phaseValue;
  }

  private isSpeech(level: number): boolean {
    if (level < this.noiseFloor) {
      this.noiseFloor = level;
    } else {
      this.noiseFloor += (level - this.noiseFloor) * NOISE_FLOOR_RISE;
    }

    return level > Math.max(this.noiseFloor * SPEECH_RATIO, SPEECH_MIN_LEVEL);
  }
}

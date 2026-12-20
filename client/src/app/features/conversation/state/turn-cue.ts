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

/**
 * Sound has to last this long to keep a turn going. A click, a cough or a rustle in the
 * silence after a turn is shorter, and does not push the next speaker's cue back.
 */
const SUSTAINED_SPEECH_MS = 100;

/**
 * The noise floor is the quietest level heard in this window. Even a long monologue has
 * breaths and gaps between words within it, so the floor stays at the room's level; and
 * when the room gets louder, the floor follows within this time.
 */
const NOISE_WINDOW_MS = 3000;

/**
 * Levels below this are no signal at all - the microphone warming up hands over a few
 * buffers of exact zeros - and would pin the noise floor at zero, making any room noise
 * look like speech.
 */
const DEAD_SIGNAL_LEVEL = 0.0001;

/**
 * Level above the noise floor where speech starts: a ratio, plus an absolute minimum.
 * The floor is the quietest moment, about 0.7 of the room's average noise, so 3.5 times
 * it is about 2.5 times the average - well clear of noise, well below a voice.
 */
const SPEECH_START_RATIO = 3.5;
const SPEECH_MIN_LEVEL = 0.003;

/**
 * Once speech has started it goes on down to this ratio. A voice dips between syllables;
 * with one threshold a quiet or distant voice would fall apart into fragments too short to
 * count, and the cue would say "wait" mid-sentence. This is still above the loudest room
 * noise (about 1.9 times the floor).
 */
const SPEECH_CONTINUE_RATIO = 2.2;

/**
 * Turns the microphone level into a turn-taking cue. Pure: fed with `(level, now)`
 * samples, so it can be tested without a microphone or a clock.
 *
 * Speech is "clearly louder than the room", where the room is the quietest moment of the
 * last few seconds: that adapts to a noisy cafe, or a fan switched on, without ever taking
 * a voice for the new silence.
 */
export class TurnCue {
  private phaseValue: TurnPhase = 'speak';
  /** Recent levels with their times, oldest first, for the noise floor. */
  private readonly recentLevels: { level: number; at: number }[] = [];
  private speechSince: number | undefined;
  private inSpeech = false;
  private lastSpeechAt = 0;
  private waitUntil = 0;

  get phase(): TurnPhase {
    return this.phaseValue;
  }

  /**
   * Feeds one level sample (RMS of the signal, 0..1) taken at `now` (ms).
   * Returns the phase after it.
   */
  update(level: number, now: number): TurnPhase {
    if (this.isSpeech(level, now)) {
      this.speechSince ??= now;
      if (now - this.speechSince >= SUSTAINED_SPEECH_MS) {
        this.lastSpeechAt = now;
      }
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

  private isSpeech(level: number, now: number): boolean {
    if (level < DEAD_SIGNAL_LEVEL) {
      this.inSpeech = false;
      return false;
    }

    const recent = this.recentLevels;
    recent.push({ level, at: now });
    while (recent[0].at <= now - NOISE_WINDOW_MS) {
      recent.shift();
    }

    let noiseFloor = level;
    for (const sample of recent) {
      noiseFloor = Math.min(noiseFloor, sample.level);
    }

    const ratio = this.inSpeech ? SPEECH_CONTINUE_RATIO : SPEECH_START_RATIO;
    this.inSpeech = level > Math.max(noiseFloor * ratio, SPEECH_MIN_LEVEL);
    return this.inSpeech;
  }
}

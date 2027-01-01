import { END_OF_TURN_MS, TurnCue, TurnPhase, WAIT_MS } from './turn-cue';

/** How often AudioRecorder measures the microphone. */
const SAMPLE_MS = 50;
const ROOM = 0.002;
const VOICE = 0.08;

describe('TurnCue', () => {
  let cue: TurnCue;
  let now: number;

  beforeEach(() => {
    cue = new TurnCue();
    now = 0;
    hear(ROOM, 1000);
  });

  /** Feeds a steady level for a while; returns the phases seen, without repeats. */
  function hear(level: number, durationMs: number): TurnPhase[] {
    const phases: TurnPhase[] = [];
    for (let elapsed = 0; elapsed < durationMs; elapsed += SAMPLE_MS) {
      now += SAMPLE_MS;
      const phase = cue.update(level, now);
      if (phases.at(-1) !== phase) {
        phases.push(phase);
      }
    }
    return phases;
  }

  it('offers the floor in a quiet room', () => {
    expect(cue.phase).toBe('speak');
  });

  it('goes from talking to waiting and back to a free floor', () => {
    hear(VOICE, 1000);
    expect(cue.phase).toBe('talking');

    expect(hear(ROOM, END_OF_TURN_MS + WAIT_MS + 2 * SAMPLE_MS)).toEqual([
      'talking',
      'wait',
      'speak',
    ]);
  });

  it('ignores a click', () => {
    hear(VOICE, SAMPLE_MS);

    expect(hear(ROOM, 500)).toEqual(['speak']);
  });

  it('does not end a turn at a breath between sentences', () => {
    hear(VOICE, 1000);

    expect(hear(ROOM, 300)).toEqual(['talking']);
    expect(hear(VOICE, 1000)).toEqual(['talking']);
  });

  it('goes back to talking when someone does not wait', () => {
    hear(VOICE, 1000);
    hear(ROOM, END_OF_TURN_MS + SAMPLE_MS);
    expect(cue.phase).toBe('wait');

    hear(VOICE, 300);

    expect(cue.phase).toBe('talking');
  });

  it('does not take room noise for speech after a microphone warms up with zeros', () => {
    cue = new TurnCue();
    hear(0, 300);

    expect(hear(0.01, 2000)).toEqual(['speak']);
  });

  it('adapts when the room gets louder', () => {
    hear(0.02, 5000);

    expect(cue.phase).toBe('speak');
  });
});

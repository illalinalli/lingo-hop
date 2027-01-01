import {
  TranscriptSegment,
  canAcceptRecording,
  canGoLive,
  formatDuration,
  groupBySpeaker,
  speakersOf,
} from './conversation.model';

const segment = (speakerLabel: string, text: string, startMs: number): TranscriptSegment => ({
  id: text,
  speakerLabel,
  text,
  startMs,
  endMs: startMs + 500,
});

describe('conversation model', () => {
  it('merges back-to-back lines of one speaker into a turn', () => {
    const turns = groupBySpeaker([
      segment('Speaker 1', 'Hello', 0),
      segment('Speaker 1', 'How are you?', 1000),
      segment('Speaker 2', 'Fine', 2000),
      segment('Speaker 1', 'Good', 3000),
    ]);

    expect(turns).toEqual([
      { speakerLabel: 'Speaker 1', startMs: 0, endMs: 1500, lines: ['Hello', 'How are you?'] },
      { speakerLabel: 'Speaker 2', startMs: 2000, endMs: 2500, lines: ['Fine'] },
      { speakerLabel: 'Speaker 1', startMs: 3000, endMs: 3500, lines: ['Good'] },
    ]);
  });

  it('lists speakers in the order they first spoke', () => {
    expect(speakersOf([segment('B', '1', 0), segment('A', '2', 1), segment('B', '3', 2)])).toEqual([
      'B',
      'A',
    ]);
  });

  it.each([
    [0, '0:00'],
    [65_999, '1:05'],
    [3_725_000, '1:02:05'],
    [-5, '0:00'],
  ])('formats %i ms as %s', (ms, text) => {
    expect(formatDuration(ms)).toBe(text);
  });

  it('allows a recording only before the first one or after a failure', () => {
    expect(
      (['Open', 'Processing', 'Live', 'Ready', 'Failed'] as const).filter(canAcceptRecording),
    ).toEqual(['Open', 'Failed']);
  });

  it('can also pick up a live stream that was cut off', () => {
    expect(canGoLive('Live')).toBe(true);
    expect(canGoLive('Processing')).toBe(false);
    expect(canGoLive('Ready')).toBe(false);
  });
});

import { PlaybackTimeline } from './playback-timeline';

describe('PlaybackTimeline', () => {
  it('plays pieces one after another', () => {
    const timeline = new PlaybackTimeline();

    expect(timeline.add(0.5, 10)).toBe(10);
    expect(timeline.add(0.5, 10.1)).toBe(10.5);
    expect(timeline.endsAt).toBe(11);
  });

  it('counts only what was played', () => {
    const timeline = new PlaybackTimeline();
    timeline.add(0.5, 10);
    timeline.add(0.5, 10);

    expect(timeline.playedMs(9)).toBe(0);
    expect(timeline.playedMs(10.75)).toBeCloseTo(750);
    expect(timeline.playedMs(20)).toBeCloseTo(1000);
  });

  it('does not count a gap while the network was slow', () => {
    const timeline = new PlaybackTimeline();
    timeline.add(0.5, 10);
    timeline.add(0.5, 12);

    expect(timeline.playedMs(11.5)).toBeCloseTo(500);
    expect(timeline.playedMs(12.25)).toBeCloseTo(750);
  });
});

/**
 * When each piece of an answer is played, on the clock of the audio output. Pieces can be apart:
 * when the network is slow, the gap is silence and not something the learner heard.
 */
export class PlaybackTimeline {
  private readonly pieces: { readonly startsAt: number; readonly seconds: number }[] = [];

  /** When the last piece ends. */
  get endsAt(): number {
    const last = this.pieces.at(-1);
    return last ? last.startsAt + last.seconds : 0;
  }

  /** Adds a piece after the others, no earlier than `earliest`; returns when it starts. */
  add(seconds: number, earliest: number): number {
    const startsAt = Math.max(this.endsAt, earliest);
    this.pieces.push({ startsAt, seconds });
    return startsAt;
  }

  /** How much audio was played by `now`. */
  playedMs(now: number): number {
    let played = 0;
    for (const piece of this.pieces) {
      played += Math.min(piece.seconds, Math.max(0, now - piece.startsAt));
    }
    return played * 1000;
  }
}

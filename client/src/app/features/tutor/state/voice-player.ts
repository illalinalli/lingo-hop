import { TUTOR_VOICE_SAMPLE_RATE } from '../../../domain/ports/tutor-talk.gateway';
import { PlaybackTimeline } from './playback-timeline';

/** A moment to spare before the first sound, so that the next piece arrives in time. */
const LEAD_SECONDS = 0.05;

/**
 * Plays the tutor's voice as it arrives, can fall silent at once, and knows how much of an
 * answer has really come out of the speaker.
 */
export class VoicePlayer {
  private readonly context = new AudioContext();
  private sources: AudioBufferSourceNode[] = [];
  private timeline = new PlaybackTimeline();
  private hasEnded = false;

  /** Create it straight from a tap: Safari and the iOS WebView start a later one suspended. */
  constructor() {
    void this.context.resume().catch(() => undefined);
  }

  get playedMs(): number {
    // What is scheduled now is heard a little later, above all over Bluetooth.
    const latency = this.context.outputLatency || this.context.baseLatency || 0;
    return this.timeline.playedMs(this.context.currentTime - latency);
  }

  /** Whether the whole answer arrived and was played. */
  get isDone(): boolean {
    const latency = this.context.outputLatency || this.context.baseLatency || 0;
    return this.hasEnded && this.context.currentTime - latency >= this.timeline.endsAt;
  }

  /** Gets ready for an answer; whatever still plays falls silent. */
  begin(): void {
    this.silence();
    this.timeline = new PlaybackTimeline();
    this.hasEnded = false;
  }

  play(pcm: Uint8Array): void {
    const samples = toFloats(pcm);
    if (samples.length === 0) {
      return;
    }

    const buffer = this.context.createBuffer(1, samples.length, TUTOR_VOICE_SAMPLE_RATE);
    buffer.copyToChannel(samples, 0);

    const source = this.context.createBufferSource();
    source.buffer = buffer;
    source.connect(this.context.destination);
    source.onended = () => (this.sources = this.sources.filter((other) => other !== source));
    this.sources.push(source);
    source.start(this.timeline.add(buffer.duration, this.context.currentTime + LEAD_SECONDS));
  }

  /** No more audio follows for this answer. */
  end(): void {
    this.hasEnded = true;
  }

  /** Falls silent at once; returns how much was played. */
  stop(): number {
    const played = this.playedMs;
    this.silence();
    return played;
  }

  close(): void {
    this.silence();
    void this.context.close().catch(() => undefined);
  }

  private silence(): void {
    for (const source of this.sources) {
      source.onended = null;
      source.stop();
      source.disconnect();
    }
    this.sources = [];
  }
}

/** 16-bit little-endian PCM to the floats Web Audio plays. */
function toFloats(pcm: Uint8Array): Float32Array<ArrayBuffer> {
  const view = new DataView(pcm.buffer, pcm.byteOffset, pcm.byteLength);
  const samples = new Float32Array(Math.floor(pcm.byteLength / 2));
  for (let i = 0; i < samples.length; i++) {
    samples[i] = view.getInt16(i * 2, true) / 0x8000;
  }
  return samples;
}

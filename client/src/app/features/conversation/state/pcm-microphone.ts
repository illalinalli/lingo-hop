import { describeMicrophoneError } from './audio-recorder';

/** The audio live transcription takes: 16 kHz, 16-bit little-endian PCM, mono. */
export const LIVE_SAMPLE_RATE = 16_000;

/** Within what Deepgram suggests for streaming transcription (20-250 ms). */
const DEFAULT_CHUNK_MS = 100;

/**
 * Echo cancellation on, so a tutor's voice played from the speaker later is not transcribed as
 * a speaker of its own. Noise suppression and gain control stay off: they treat the voice
 * across the table as background, and diarization needs every voice as it is.
 */
const LIVE_MICROPHONE: MediaTrackConstraints = {
  echoCancellation: true,
  noiseSuppression: false,
  autoGainControl: false,
  channelCount: 1,
};

/** Served from `public/`. */
const WORKLET_PATH = 'pcm-capture-worklet.js';
const WORKLET_NAME = 'pcm-capture';

/** Buffer size for the ScriptProcessor fallback: ~85-93 ms at 44.1/48 kHz. */
const SCRIPT_PROCESSOR_BUFFER = 4096;

export class MicrophoneError extends Error {}

/**
 * The microphone as raw PCM for live transcription. `MediaRecorder` is no use here: Safari
 * and the iOS Telegram WebView record MP4, whose chunks cannot be streamed. Web Audio gives
 * the same samples on every platform; they are downsampled to 16 kHz and converted to 16-bit
 * integers, in an AudioWorklet where there is one (iOS 14.5+, Android WebView) and on the
 * main thread with a ScriptProcessor where there is not.
 */
export class PcmMicrophone {
  private context: AudioContext | undefined;
  private stream: MediaStream | undefined;
  private nodes: AudioNode[] = [];
  private stopped = false;
  private readonly chunkSamples: number;

  constructor(chunkMs = DEFAULT_CHUNK_MS) {
    this.chunkSamples = (LIVE_SAMPLE_RATE * chunkMs) / 1000;
  }

  static get isSupported(): boolean {
    return (
      typeof window !== 'undefined' &&
      typeof AudioContext !== 'undefined' &&
      !!navigator.mediaDevices?.getUserMedia
    );
  }

  /**
   * Opens the microphone and calls `onChunk` with ~100 ms of PCM at a time. Call it straight
   * from a tap: the AudioContext is created before the first `await`, while the tap still
   * counts as a user gesture - Safari and the iOS WebView start a later one suspended.
   *
   * @throws {MicrophoneError} the microphone could not be opened.
   */
  async start(onChunk: (chunk: Uint8Array) => void): Promise<void> {
    const context = new AudioContext();
    this.context = context;
    void context.resume().catch(() => undefined);

    try {
      const stream = await navigator.mediaDevices.getUserMedia({ audio: LIVE_MICROPHONE });
      this.stream = stream;
      if (this.stopped) {
        this.release();
        return;
      }

      const source = context.createMediaStreamSource(stream);

      // Audio graphs only run when something pulls on them: end in the speakers, silenced.
      const sink = context.createGain();
      sink.gain.value = 0;
      sink.connect(context.destination);

      const capture =
        (await this.createWorklet(context, onChunk)) ??
        this.createScriptProcessor(context, onChunk);
      if (this.stopped) {
        this.release();
        return;
      }

      source.connect(capture);
      capture.connect(sink);
      this.nodes = [source, capture, sink];

      await context.resume();
    } catch (error) {
      this.release();
      throw new MicrophoneError(describeMicrophoneError(error));
    }
  }

  /** Turns the microphone off, which also hides the browser's "recording" indicator. */
  stop(): void {
    this.stopped = true;
    this.release();
  }

  private async createWorklet(
    context: AudioContext,
    onChunk: (chunk: Uint8Array) => void,
  ): Promise<AudioNode | undefined> {
    if (!context.audioWorklet || typeof AudioWorkletNode === 'undefined') {
      return undefined;
    }

    try {
      await context.audioWorklet.addModule(new URL(WORKLET_PATH, document.baseURI).href);
      const node = new AudioWorkletNode(context, WORKLET_NAME, {
        numberOfInputs: 1,
        numberOfOutputs: 1,
        outputChannelCount: [1],
        processorOptions: { targetSampleRate: LIVE_SAMPLE_RATE, chunkSamples: this.chunkSamples },
      });
      node.port.onmessage = (event: MessageEvent<ArrayBuffer>) =>
        onChunk(new Uint8Array(event.data));
      return node;
    } catch {
      // The module did not load; the fallback works everywhere.
      return undefined;
    }
  }

  private createScriptProcessor(
    context: AudioContext,
    onChunk: (chunk: Uint8Array) => void,
  ): AudioNode {
    const processor = context.createScriptProcessor(SCRIPT_PROCESSOR_BUFFER, 1, 1);
    const downsampler = new PcmDownsampler(
      context.sampleRate,
      LIVE_SAMPLE_RATE,
      this.chunkSamples,
      onChunk,
    );
    processor.onaudioprocess = (event) => downsampler.push(event.inputBuffer.getChannelData(0));
    return processor;
  }

  private release(): void {
    for (const node of this.nodes) {
      node.disconnect();
      // Checked by shape: AudioWorkletNode does not exist at all on older WebViews.
      if ('port' in node) {
        (node as AudioWorkletNode).port.onmessage = null;
      }
      if ('onaudioprocess' in node) {
        (node as ScriptProcessorNode).onaudioprocess = null;
      }
    }
    this.nodes = [];
    this.stream?.getTracks().forEach((track) => track.stop());
    this.stream = undefined;
    void this.context?.close().catch(() => undefined);
    this.context = undefined;
  }
}

/**
 * Downsamples float audio to 16-bit PCM at `targetRate`, averaging each output sample's share
 * of input samples, and hands it over in chunks of `chunkSamples`. The same as
 * `public/pcm-capture-worklet.js`, for the main thread.
 */
export class PcmDownsampler {
  private readonly ratio: number;
  private chunk: Int16Array;
  private filled = 0;
  private position = 0;
  private sum = 0;
  private count = 0;

  constructor(
    inputRate: number,
    targetRate: number,
    private readonly chunkSamples: number,
    private readonly onChunk: (chunk: Uint8Array) => void,
  ) {
    this.ratio = inputRate / targetRate;
    this.chunk = new Int16Array(chunkSamples);
  }

  push(samples: Float32Array): void {
    for (let i = 0; i < samples.length; i++) {
      this.sum += samples[i];
      this.count++;
      this.position++;
      if (this.position < this.ratio) {
        continue;
      }

      this.position -= this.ratio;
      const value = Math.max(-1, Math.min(1, this.sum / this.count));
      this.chunk[this.filled++] = value < 0 ? value * 0x8000 : value * 0x7fff;
      this.sum = 0;
      this.count = 0;

      if (this.filled === this.chunkSamples) {
        // Int16Array is little-endian on every platform the app runs on.
        this.onChunk(new Uint8Array(this.chunk.buffer));
        this.chunk = new Int16Array(this.chunkSamples);
        this.filled = 0;
      }
    }
  }
}

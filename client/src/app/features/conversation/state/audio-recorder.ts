import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { MAX_RECORDING_BYTES } from '../../../domain/models/conversation.model';
import { TurnCue, TurnPhase } from './turn-cue';

export type RecorderState = 'idle' | 'starting' | 'recording' | 'recorded';

/**
 * Containers to try, best first: Opus in WebM (Chrome, Firefox, Android WebView), then MP4
 * (Safari and the iOS Telegram WebView). All of them are accepted by the API.
 */
const PREFERRED_MIME_TYPES = [
  'audio/webm;codecs=opus',
  'audio/webm',
  'audio/ogg;codecs=opus',
  'audio/mp4',
] as const;

/** Plenty for speech, and about 50 minutes fit in the 25 MB upload limit. */
const AUDIO_BITS_PER_SECOND = 64_000;

/** Stop on our own a little before the API's size limit, leaving room for the last chunk. */
const SIZE_SAFETY_MARGIN_BYTES = 512 * 1024;

/**
 * The microphone as it is, without the processing browsers apply for calls. Echo cancellation,
 * noise suppression and automatic gain control keep one voice close to the microphone and
 * treat the rest as background - which is exactly the second speaker sitting across the table.
 * Diarization needs every voice, with its own loudness and timbre, so all three are off.
 */
const RAW_MICROPHONE: MediaTrackConstraints = {
  echoCancellation: false,
  noiseSuppression: false,
  autoGainControl: false,
  channelCount: 1,
};

/** How often MediaRecorder hands over data - also how often the size is checked. */
const CHUNK_MS = 1000;

/** How often the microphone level is measured for the turn-taking cue. */
const LEVEL_SAMPLE_MS = 50;

/** Level (RMS) that fills the level meter; speech close to a phone is around 0.05-0.15. */
const FULL_SCALE_LEVEL = 0.15;

/**
 * Microphone recording through `MediaRecorder`. Scoped to the page that provides it: the
 * microphone is released when recording stops and when the page goes away.
 */
@Injectable()
export class AudioRecorder {
  private readonly stateSignal = signal<RecorderState>('idle');
  private readonly elapsedSignal = signal(0);
  private readonly recordingSignal = signal<Blob | null>(null);
  private readonly errorSignal = signal<string | null>(null);
  private readonly hitSizeLimitSignal = signal(false);
  private readonly turnPhaseSignal = signal<TurnPhase | null>(null);
  private readonly levelSignal = signal(0);

  private recorder: MediaRecorder | undefined;
  private stream: MediaStream | undefined;
  private chunks: Blob[] = [];
  private recordedBytes = 0;
  private startedAt = 0;
  private ticker: ReturnType<typeof setInterval> | undefined;
  private audioContext: AudioContext | undefined;
  private levelSampler: ReturnType<typeof setInterval> | undefined;

  readonly state = this.stateSignal.asReadonly();
  readonly elapsedMs = this.elapsedSignal.asReadonly();
  /** The finished recording, once stopped. */
  readonly recording = this.recordingSignal.asReadonly();
  readonly error = this.errorSignal.asReadonly();
  /** Recording stopped by itself because it reached the upload size limit. */
  readonly hitSizeLimit = this.hitSizeLimitSignal.asReadonly();
  readonly isRecording = computed(() => this.stateSignal() === 'recording');
  /**
   * Turn-taking cue while recording: who should talk now. Null when not recording, or when
   * the browser cannot measure the microphone level (the recording itself still works).
   */
  readonly turnPhase = this.turnPhaseSignal.asReadonly();
  /** Current microphone level, 0..1, for a level meter. */
  readonly level = this.levelSignal.asReadonly();

  readonly isSupported =
    typeof window !== 'undefined' &&
    typeof window.MediaRecorder !== 'undefined' &&
    !!navigator.mediaDevices?.getUserMedia;

  constructor() {
    inject(DestroyRef).onDestroy(() => this.release());
  }

  async start(): Promise<void> {
    if (this.stateSignal() === 'starting' || this.stateSignal() === 'recording') {
      return;
    }

    if (!this.isSupported) {
      this.errorSignal.set('Recording is not supported in this browser.');
      return;
    }

    this.discard();
    this.stateSignal.set('starting');

    // Created before the first await, while the tap still counts as a user gesture: Safari
    // and the iOS WebView start an AudioContext created later suspended, and it measures silence.
    this.audioContext = createAudioContext();

    try {
      this.stream = await navigator.mediaDevices.getUserMedia({ audio: RAW_MICROPHONE });
    } catch (error) {
      this.releaseMicrophone();
      this.stateSignal.set('idle');
      this.errorSignal.set(describeMicrophoneError(error));
      return;
    }

    const mimeType = PREFERRED_MIME_TYPES.find((type) => MediaRecorder.isTypeSupported(type));
    const recorder = new MediaRecorder(this.stream, {
      ...(mimeType ? { mimeType } : {}),
      audioBitsPerSecond: AUDIO_BITS_PER_SECOND,
    });

    recorder.ondataavailable = (event) => {
      if (event.data.size === 0) {
        return;
      }

      this.chunks.push(event.data);
      this.recordedBytes += event.data.size;

      if (recorder.state === 'recording' && this.recordedBytes >= MAX_RECORDING_BYTES - SIZE_SAFETY_MARGIN_BYTES) {
        this.hitSizeLimitSignal.set(true);
        this.stop();
      }
    };

    recorder.onstop = () => {
      const type = recorder.mimeType || mimeType || 'audio/webm';
      this.recordingSignal.set(this.chunks.length > 0 ? new Blob(this.chunks, { type }) : null);
      this.stateSignal.set(this.chunks.length > 0 ? 'recorded' : 'idle');
      this.releaseMicrophone();
    };

    recorder.onerror = () => {
      this.errorSignal.set('Recording stopped unexpectedly.');
      this.stop();
    };

    this.recorder = recorder;
    this.startedAt = Date.now();
    this.elapsedSignal.set(0);
    this.ticker = setInterval(() => this.elapsedSignal.set(Date.now() - this.startedAt), 250);

    recorder.start(CHUNK_MS);
    this.stateSignal.set('recording');
    this.startTurnCue(this.stream);
  }

  /** Finishes the recording; `recording` is set once the browser hands over the last chunk. */
  stop(): void {
    clearInterval(this.ticker);
    this.ticker = undefined;
    this.stopTurnCue();

    if (this.recorder && this.recorder.state !== 'inactive') {
      this.elapsedSignal.set(Date.now() - this.startedAt);
      this.recorder.stop();
    }
  }

  /** Throws the recording away so a new one can be made. */
  discard(): void {
    this.chunks = [];
    this.recordedBytes = 0;
    this.recordingSignal.set(null);
    this.errorSignal.set(null);
    this.hitSizeLimitSignal.set(false);
    this.elapsedSignal.set(0);
    if (this.stateSignal() === 'recorded') {
      this.stateSignal.set('idle');
    }
  }

  private release(): void {
    clearInterval(this.ticker);
    this.stopTurnCue();
    if (this.recorder && this.recorder.state !== 'inactive') {
      this.recorder.onstop = null;
      this.recorder.stop();
    }
    this.releaseMicrophone();
  }

  /** Turns the microphone off, which also hides the browser's "recording" indicator. */
  private releaseMicrophone(): void {
    this.stopTurnCue();
    void this.audioContext?.close().catch(() => undefined);
    this.audioContext = undefined;
    this.stream?.getTracks().forEach((track) => track.stop());
    this.stream = undefined;
    this.recorder = undefined;
  }

  /**
   * Measures the microphone level next to the recording - the analyser only listens, it is
   * not connected to the speakers or to the recorder - and turns it into the turn cue.
   */
  private startTurnCue(stream: MediaStream): void {
    const context = this.audioContext;
    if (!context) {
      return;
    }

    try {
      const analyser = context.createAnalyser();
      analyser.fftSize = 1024;
      context.createMediaStreamSource(stream).connect(analyser);
      void context.resume().catch(() => undefined);

      const samples = new Float32Array(analyser.fftSize);
      const cue = new TurnCue();
      this.turnPhaseSignal.set(cue.phase);

      this.levelSampler = setInterval(() => {
        analyser.getFloatTimeDomainData(samples);
        const level = rootMeanSquare(samples);
        this.levelSignal.set(Math.min(1, level / FULL_SCALE_LEVEL));
        this.turnPhaseSignal.set(cue.update(level, performance.now()));
      }, LEVEL_SAMPLE_MS);
    } catch {
      // No level, no cue - recording goes on regardless.
      this.stopTurnCue();
    }
  }

  private stopTurnCue(): void {
    clearInterval(this.levelSampler);
    this.levelSampler = undefined;
    this.turnPhaseSignal.set(null);
    this.levelSignal.set(0);
  }
}

function createAudioContext(): AudioContext | undefined {
  try {
    return typeof AudioContext === 'undefined' ? undefined : new AudioContext();
  } catch {
    return undefined;
  }
}

function rootMeanSquare(samples: Float32Array): number {
  let sum = 0;
  for (const sample of samples) {
    sum += sample * sample;
  }
  return Math.sqrt(sum / samples.length);
}

/** What to tell the learner when `getUserMedia` fails. */
export function describeMicrophoneError(error: unknown): string {
  const name = error instanceof DOMException ? error.name : '';
  switch (name) {
    case 'NotAllowedError':
    case 'SecurityError':
      return 'Microphone access was denied. Allow it in your settings and try again.';
    case 'NotFoundError':
      return 'No microphone was found.';
    case 'NotReadableError':
      return 'The microphone is busy in another app.';
    default:
      return 'Could not start the microphone.';
  }
}

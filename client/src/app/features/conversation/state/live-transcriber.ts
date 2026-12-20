import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import {
  LiveInterim,
  LiveUtterance,
  groupBySpeaker,
  speakersOf,
} from '../../../domain/models/conversation.model';
import {
  LiveTranscriptionError,
  LiveTranscriptionGateway,
  LiveTranscriptionSession,
} from '../../../domain/ports/live-transcription.gateway';
import { MicrophoneError, PcmMicrophone } from './pcm-microphone';

export type LiveState = 'idle' | 'connecting' | 'live' | 'stopping';

/** How long Stop waits for the server to save the last words. */
const FINISH_TIMEOUT_MS = 20_000;

/** Audio kept while the connection opens: 10 s of 100 ms chunks. */
const MAX_PENDING_CHUNKS = 100;

/**
 * Live transcription of a conversation: the microphone streamed to the API, and the lines
 * coming back - finished ones by speaker, and the one being spoken. Scoped to the page that
 * provides it: everything is closed when the page goes away.
 */
@Injectable()
export class LiveTranscriber {
  private readonly gateway = inject(LiveTranscriptionGateway);

  private readonly stateSignal = signal<LiveState>('idle');
  private readonly utterancesSignal = signal<readonly LiveUtterance[]>([]);
  private readonly interimSignal = signal<LiveInterim | null>(null);
  private readonly errorSignal = signal<string | null>(null);
  private readonly elapsedSignal = signal(0);

  private microphone: PcmMicrophone | undefined;
  private session: LiveTranscriptionSession | undefined;
  private pending: Uint8Array[] = [];
  private ticker: ReturnType<typeof setInterval> | undefined;
  /** Bumped by every start and cancel, so callbacks of an older run are ignored. */
  private run = 0;

  readonly state = this.stateSignal.asReadonly();
  readonly utterances = this.utterancesSignal.asReadonly();
  /** The line being spoken; null when nobody is. */
  readonly interim = this.interimSignal.asReadonly();
  readonly error = this.errorSignal.asReadonly();
  readonly elapsedMs = this.elapsedSignal.asReadonly();
  readonly isActive = computed(() => this.stateSignal() !== 'idle');
  readonly turns = computed(() => groupBySpeaker(this.utterancesSignal()));
  readonly speakers = computed(() => speakersOf(this.utterancesSignal()));
  readonly isSupported = PcmMicrophone.isSupported;

  constructor() {
    inject(DestroyRef).onDestroy(() => this.cancel());
  }

  /**
   * Opens the microphone and the connection. Call it straight from a tap (see
   * {@link PcmMicrophone.start}). `onEnded` runs when transcription stops by itself - the
   * connection broke or the server ended it - but not after {@link stop}.
   */
  async start(sessionId: string, onEnded: () => void): Promise<void> {
    if (this.stateSignal() !== 'idle') {
      return;
    }

    if (!this.isSupported) {
      this.errorSignal.set('Live transcription is not supported in this browser.');
      return;
    }

    this.utterancesSignal.set([]);
    this.interimSignal.set(null);
    this.errorSignal.set(null);
    this.elapsedSignal.set(0);
    this.pending = [];
    this.stateSignal.set('connecting');

    const run = ++this.run;
    const microphone = new PcmMicrophone();
    this.microphone = microphone;

    // The microphone first, synchronously, while the tap still counts as a gesture - and
    // before connecting, so a denied microphone does not mark the conversation live. What is
    // said while the connection opens is kept in `pending`.
    try {
      await microphone.start((chunk) => this.forward(chunk));
    } catch (error) {
      if (run === this.run) {
        this.fail(error);
      }
      return;
    }

    if (run !== this.run) {
      return;
    }

    let session: LiveTranscriptionSession;
    try {
      session = await this.gateway.open(sessionId, {
        interim: (interim) => this.interimSignal.set(interim.text ? interim : null),
        final: (utterance) => {
          this.utterancesSignal.update((utterances) => [...utterances, utterance]);
          this.interimSignal.set(null);
        },
      });
    } catch (error) {
      if (run === this.run) {
        this.fail(error);
      }
      return;
    }

    if (run !== this.run) {
      // Cancelled while connecting.
      session.abort();
      return;
    }

    this.session = session;
    for (const chunk of this.pending) {
      session.send(chunk);
    }
    this.pending = [];

    const startedAt = Date.now();
    this.ticker = setInterval(() => this.elapsedSignal.set(Date.now() - startedAt), 250);
    this.stateSignal.set('live');

    session.result.then(
      () => this.endedByServer(run, null, onEnded),
      (error: unknown) => this.endedByServer(run, describe(error), onEnded),
    );
  }

  /**
   * Stops the microphone and waits until the server has saved the last words.
   * @returns whether everything said was saved.
   */
  async stop(): Promise<boolean> {
    if (this.stateSignal() === 'connecting') {
      this.cancel();
      return true;
    }

    const session = this.session;
    if (this.stateSignal() !== 'live' || !session) {
      return true;
    }

    this.stateSignal.set('stopping');
    this.stopMicrophone();

    try {
      await session.finish(FINISH_TIMEOUT_MS);
      return true;
    } catch (error) {
      this.errorSignal.set(describe(error));
      return false;
    } finally {
      this.session = undefined;
      this.interimSignal.set(null);
      this.stateSignal.set('idle');
    }
  }

  private forward(chunk: Uint8Array): void {
    if (this.session) {
      this.session.send(chunk);
    } else if (this.pending.length < MAX_PENDING_CHUNKS) {
      this.pending.push(chunk);
    }
  }

  /** The server ended the transcription without being asked to - unless Stop was tapped. */
  private endedByServer(run: number, error: string | null, onEnded: () => void): void {
    if (run !== this.run || this.stateSignal() !== 'live') {
      return;
    }

    this.stopMicrophone();
    this.session?.abort();
    this.session = undefined;
    this.interimSignal.set(null);
    this.errorSignal.set(error ?? 'Live transcription was stopped.');
    this.stateSignal.set('idle');
    onEnded();
  }

  /** Starting did not work out. */
  private fail(error: unknown): void {
    this.stopMicrophone();
    this.pending = [];
    this.errorSignal.set(describe(error));
    this.stateSignal.set('idle');
  }

  private cancel(): void {
    this.run++;
    this.stopMicrophone();
    this.session?.abort();
    this.session = undefined;
    this.pending = [];
    this.interimSignal.set(null);
    this.stateSignal.set('idle');
  }

  private stopMicrophone(): void {
    clearInterval(this.ticker);
    this.ticker = undefined;
    this.microphone?.stop();
    this.microphone = undefined;
  }
}

function describe(error: unknown): string {
  return error instanceof LiveTranscriptionError || error instanceof MicrophoneError
    ? error.message
    : 'Live transcription stopped unexpectedly.';
}

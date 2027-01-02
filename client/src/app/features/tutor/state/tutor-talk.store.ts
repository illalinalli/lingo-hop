import { DOCUMENT, DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { GetTutorSessionUseCase } from '../../../application/tutor/get-tutor-session.use-case';
import { LoadTutorOverviewUseCase } from '../../../application/tutor/load-tutor-overview.use-case';
import { TutorPhase, TutorSession, TutorTurn } from '../../../domain/models/tutor.model';
import {
  TutorTalkConnection,
  TutorTalkError,
  TutorTalkGateway,
  TutorTalkHandlers,
} from '../../../domain/ports/tutor-talk.gateway';
import { MicrophoneError } from '../../conversation/state/pcm-microphone';
import { TalkDevices } from './talk-devices';

export type TalkState = 'idle' | 'connecting' | 'talking' | 'ending';

/** How often the server hears how far the tutor's answer was played. */
const PROGRESS_MS = 200;

/** How long ending waits for the server to save the last words. */
const FINISH_TIMEOUT_MS = 15_000;

/**
 * How long the room still carries the tutor's voice after the phone has played it. The learner
 * is not heard for that long, so not longer than needed.
 */
const ECHO_MS = 250;

/** Microphone audio kept while the connection opens: 5 s of 100 ms chunks. */
const MAX_PENDING_CHUNKS = 50;

/**
 * One conversation with the tutor: what was said, and talking live. The server leads - it
 * decides whose turn it is - and this side does what only a phone can: record, play, fall
 * silent at once, and tell how much was really heard. Scoped to the page that provides it.
 */
@Injectable()
export class TutorTalkStore {
  private readonly getSession = inject(GetTutorSessionUseCase);
  private readonly overview = inject(LoadTutorOverviewUseCase);
  private readonly gateway = inject(TutorTalkGateway);
  private readonly devices = inject(TalkDevices);
  private readonly document = inject(DOCUMENT);

  private readonly sessionState = signal<TutorSession | null>(null);
  private readonly loadingState = signal(true);
  private readonly turnsState = signal<readonly TutorTurn[]>([]);
  private readonly stateSignal = signal<TalkState>('idle');
  private readonly phaseSignal = signal<TutorPhase>('Listening');
  private readonly hearingSignal = signal('');
  private readonly speakingSignal = signal('');
  private readonly timeLeftSignal = signal<number | null>(null);
  private readonly headphonesSignal = signal(false);
  private readonly messageSignal = signal<string | null>(null);
  private readonly testPartsSignal = signal(false);

  private microphone: ReturnType<TalkDevices['microphone']> | undefined;
  private player: ReturnType<TalkDevices['player']> | undefined;
  private connection: TutorTalkConnection | undefined;
  private pending: Uint8Array[] = [];
  private progress: ReturnType<typeof setInterval> | undefined;
  /** The answer being played, until its end was reported. */
  private playing = 0;
  /** The newest answer begun; audio of older ones is dropped. */
  private newest = 0;
  private sentences: { readonly text: string; readonly fromMs: number }[] = [];
  private receivedMs = 0;
  /** Until when the microphone may still hear the end of an answer. */
  private echoUntil = 0;
  /** Bumped by every start and cancel, so callbacks of an older run are ignored. */
  private run = 0;

  readonly session = this.sessionState.asReadonly();
  readonly isLoading = this.loadingState.asReadonly();
  readonly turns = this.turnsState.asReadonly();
  readonly state = this.stateSignal.asReadonly();
  readonly phase = this.phaseSignal.asReadonly();
  /** What the learner is saying right now. */
  readonly hearing = this.hearingSignal.asReadonly();
  /** The sentence the tutor is saying right now. */
  readonly speaking = this.speakingSignal.asReadonly();
  readonly timeLeft = this.timeLeftSignal.asReadonly();
  /**
   * With headphones the learner can speak over the tutor. Without, the microphone would hear the
   * tutor from the speaker and take it for the learner, so the two take turns. Off until the
   * learner says so: that always works.
   */
  readonly hasHeadphones = this.headphonesSignal.asReadonly();
  /** Something the learner should know: an error, or why the conversation ended. */
  readonly message = this.messageSignal.asReadonly();
  readonly hasTestParts = this.testPartsSignal.asReadonly();
  readonly isActive = computed(() => this.stateSignal() !== 'idle');
  readonly canInterrupt = computed(
    () => this.stateSignal() === 'talking' && this.phaseSignal() !== 'Listening',
  );
  readonly isSupported = this.devices.areSupported;

  constructor() {
    const onVisibility = () => this.endIfHidden();
    this.document.addEventListener('visibilitychange', onVisibility);
    inject(DestroyRef).onDestroy(() => {
      this.document.removeEventListener('visibilitychange', onVisibility);
      this.cancel();
    });
  }

  async load(sessionId: string): Promise<void> {
    this.loadingState.set(true);
    // Only for a note on the page, so nothing waits for it.
    this.overview.hasTestParts().then(
      (hasTestParts) => this.testPartsSignal.set(hasTestParts),
      () => undefined,
    );
    try {
      const session = await this.getSession.execute(sessionId);
      this.sessionState.set(session);
      this.turnsState.set(session.turns);
    } catch {
      // Already surfaced by the HTTP error interceptor.
      this.sessionState.set(null);
    } finally {
      this.loadingState.set(false);
    }
  }

  /** Opens the microphone, the voice and the connection. Call it straight from a tap. */
  async start(): Promise<void> {
    const session = this.sessionState();
    if (!session || this.stateSignal() !== 'idle') {
      return;
    }

    const run = ++this.run;
    this.messageSignal.set(null);
    this.hearingSignal.set('');
    this.speakingSignal.set('');
    this.phaseSignal.set('Listening');
    this.stateSignal.set('connecting');
    this.pending = [];
    this.playing = 0;
    this.newest = 0;

    // Both before the first await, while the tap still counts as a gesture.
    this.player = this.devices.player();
    const microphone = this.devices.microphone();
    this.microphone = microphone;

    try {
      await microphone.start((chunk) => this.forward(chunk));
      if (run !== this.run) {
        return;
      }

      const connection = await this.gateway.open(session.id, this.handlers(run));
      if (run !== this.run) {
        connection.abort();
        return;
      }

      this.connection = connection;
      this.pending.forEach((chunk) => connection.sendAudio(chunk));
      this.pending = [];
      this.progress = setInterval(() => this.reportProgress(), PROGRESS_MS);
      this.stateSignal.set('talking');
      connection.result.then(
        () => this.endedByServer(run, null),
        (error: unknown) => this.endedByServer(run, describe(error)),
      );
      this.endIfHidden();
    } catch (error) {
      if (run === this.run) {
        this.close();
        this.messageSignal.set(describe(error));
      }
    }
  }

  useHeadphones(hasHeadphones: boolean): void {
    this.headphonesSignal.set(hasHeadphones);
  }

  /** Stops the tutor's answer at once; only what was heard of it is kept. */
  interrupt(): void {
    if (this.canInterrupt()) {
      this.stopPlaying(this.newest);
      this.phaseSignal.set('Listening');
    }
  }

  /** Ends the conversation and waits until the last words are saved. */
  async end(): Promise<void> {
    const connection = this.connection;
    if (this.stateSignal() !== 'talking' || !connection) {
      this.cancel();
      return;
    }

    this.stateSignal.set('ending');
    this.stopPlaying(this.newest);
    this.microphone?.stop();
    const run = this.run;
    try {
      await connection.finish(FINISH_TIMEOUT_MS);
    } catch (error) {
      if (run === this.run) {
        this.messageSignal.set(describe(error));
      }
    } finally {
      if (run === this.run) {
        this.close();
      }
    }
  }

  /**
   * With the screen locked or another app in front, a phone may cut off the microphone, while
   * the talking time still runs. So the conversation ends there, and its words are saved.
   */
  private endIfHidden(): void {
    if (this.document.hidden && this.stateSignal() === 'talking') {
      this.messageSignal.set('The conversation stopped because you left the app.');
      void this.end();
    }
  }

  private handlers(run: number): TutorTalkHandlers {
    const current =
      <T extends unknown[]>(handle: (...args: T) => void) =>
      (...args: T): void => {
        if (run === this.run) {
          handle(...args);
        }
      };

    return {
      phase: current((phase, reply) => {
        this.phaseSignal.set(phase);
        if (phase === 'Thinking') {
          this.messageSignal.set(null);
          this.newest = reply;
          this.playing = reply;
          this.sentences = [];
          this.receivedMs = 0;
          this.player?.begin();
        }
      }),
      hearing: current((text) => this.hearingSignal.set(text)),
      turn: current((turn) => {
        this.turnsState.update((turns) => [...turns, turn]);
        (turn.speaker === 'Learner' ? this.hearingSignal : this.speakingSignal).set('');
      }),
      sentence: current((reply, text) => {
        if (reply === this.playing) {
          this.sentences.push({ text, fromMs: this.receivedMs });
        }
      }),
      audio: current((reply, pcm) => {
        if (reply === this.playing) {
          this.player?.play(pcm);
          this.receivedMs += pcm.byteLength / 48;
        }
      }),
      replyEnded: current((reply) => {
        if (reply === this.playing) {
          this.player?.end();
        }
      }),
      interrupted: current((reply) => this.stopPlaying(reply)),
      corrections: current((turnId, corrections) =>
        this.turnsState.update((turns) =>
          turns.map((turn) => (turn.id === turnId ? { ...turn, corrections } : turn)),
        ),
      ),
      timeLeft: current((seconds) => this.timeLeftSignal.set(seconds)),
      notice: current((message) => this.messageSignal.set(message)),
    };
  }

  /** Silence first, then the news: how much of the answer was heard. */
  private stopPlaying(reply: number): void {
    if (reply === 0 || reply !== this.playing || !this.player) {
      return;
    }

    const playedMs = this.player.stop();
    this.endPlaying();
    this.speakingSignal.set('');
    this.connection?.sendPlayback({ reply, playedMs, isOver: true });
  }

  private reportProgress(): void {
    const player = this.player;
    if (!player || this.playing === 0 || this.receivedMs === 0) {
      return;
    }

    const playedMs = player.playedMs;
    const isOver = player.isDone;
    this.connection?.sendPlayback({ reply: this.playing, playedMs, isOver });
    if (isOver) {
      this.endPlaying();
      return;
    }

    const sentence = this.sentences.filter(({ fromMs }) => fromMs <= playedMs).at(-1);
    this.speakingSignal.set(sentence?.text ?? '');
  }

  private endPlaying(): void {
    if (this.receivedMs > 0) {
      this.echoUntil = Date.now() + ECHO_MS;
    }
    this.playing = 0;
  }

  private get hearsTutor(): boolean {
    const isPlaying = this.playing !== 0 && this.receivedMs > 0;
    return !this.headphonesSignal() && (isPlaying || Date.now() < this.echoUntil);
  }

  private forward(chunk: Uint8Array): void {
    if (this.connection) {
      // Silence and not nothing: the recognizer tells the time by the audio it gets.
      this.connection.sendAudio(this.hearsTutor ? new Uint8Array(chunk.length) : chunk);
    } else if (this.pending.length < MAX_PENDING_CHUNKS) {
      this.pending.push(chunk);
    }
  }

  /** The server ended the conversation - out of time, or broken - unless End was tapped. */
  private endedByServer(run: number, error: string | null): void {
    if (run !== this.run || this.stateSignal() !== 'talking') {
      return;
    }

    this.close();
    this.messageSignal.set(error ?? 'The conversation ended.');
  }

  private cancel(): void {
    this.run++;
    this.close();
  }

  private close(): void {
    clearInterval(this.progress);
    this.progress = undefined;
    this.microphone?.stop();
    this.microphone = undefined;
    this.player?.close();
    this.player = undefined;
    this.connection?.abort();
    this.connection = undefined;
    this.pending = [];
    this.playing = 0;
    this.echoUntil = 0;
    this.hearingSignal.set('');
    this.speakingSignal.set('');
    this.stateSignal.set('idle');
  }
}

function describe(error: unknown): string {
  return error instanceof TutorTalkError || error instanceof MicrophoneError
    ? error.message
    : 'The conversation stopped unexpectedly.';
}

import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  effect,
  inject,
  input,
  viewChild,
} from '@angular/core';
import { Router } from '@angular/router';
import { LoadLearnerProfileUseCase } from '../../application/learner/load-learner-profile.use-case';
import { LearnerStore } from '../../core/state/learner.store';
import { TelegramService } from '../../core/telegram/telegram.service';
import { formatDuration } from '../../domain/models/conversation.model';
import { EmptyState } from '../../shared/ui/empty-state/empty-state';
import { Spinner } from '../../shared/ui/spinner/spinner';
import { PersonRow } from '../friends/ui/person-row/person-row';
import { ShellStore } from '../shell/state/shell.store';
import { STATUS_LABELS, loadLearnerIfNeeded } from './conversation-status';
import { AudioRecorder } from './state/audio-recorder';
import { LiveTranscriber } from './state/live-transcriber';
import { TurnPhase } from './state/turn-cue';
import { ConversationSessionStore } from './state/conversation-session.store';

/** Speaker colours; a fifth speaker reuses the first. */
const SPEAKER_TONES = 4;

/** What the turn-taking cue says in each phase. */
const TURN_CUES: Record<TurnPhase, { title: string; note: string }> = {
  speak: { title: 'Your turn', note: 'Anyone can start talking.' },
  talking: { title: 'Speaking…', note: 'Go on - the others wait for their turn.' },
  wait: { title: 'Wait…', note: 'A short pause before the next answer.' },
};

/**
 * One conversation: who is in it, recording and sending the audio - or transcribing it live -
 * and the transcript split by speaker.
 */
@Component({
  selector: 'lh-conversation-session-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, EmptyState, PersonRow, Spinner],
  providers: [ConversationSessionStore, AudioRecorder, LiveTranscriber],
  templateUrl: './conversation-session-page.html',
  styleUrls: ['./conversation-pages.scss', './conversation-session-page.scss'],
})
export default class ConversationSessionPage {
  /** Bound from the `/conversations/:sessionId` route. */
  readonly sessionId = input.required<string>();

  private readonly router = inject(Router);
  private readonly telegram = inject(TelegramService);
  private readonly learner = inject(LearnerStore);

  protected readonly store = inject(ConversationSessionStore);
  protected readonly recorder = inject(AudioRecorder);
  protected readonly live = inject(LiveTranscriber);
  private readonly liveEnd = viewChild<ElementRef<HTMLElement>>('liveEnd');
  protected readonly statusLabels = STATUS_LABELS;
  protected readonly formatDuration = formatDuration;
  protected readonly turnCues = TURN_CUES;

  protected readonly myId = computed(() => this.learner.profile()?.id);

  protected readonly recordingSize = computed(() => {
    const bytes = this.recorder.recording()?.size ?? 0;
    return bytes >= 1024 * 1024 ? `${(bytes / (1024 * 1024)).toFixed(1)} MB` : `${Math.ceil(bytes / 1024)} KB`;
  });

  constructor() {
    inject(ShellStore).setChrome('Conversation', true, '/conversations');
    loadLearnerIfNeeded(this.learner, inject(LoadLearnerProfileUseCase));

    effect(() => {
      void this.store.load(this.sessionId());
    });

    // A light tap when the floor is free again, so nobody has to watch the screen.
    let previousPhase: TurnPhase | null = null;
    effect(() => {
      const phase = this.recorder.turnPhase();
      if (phase === 'speak' && previousPhase === 'wait') {
        this.telegram.tap();
      }
      previousPhase = phase;
    });

    // Keep the newest live line in view while people talk.
    effect(() => {
      this.live.utterances();
      this.live.interim();
      const end = this.liveEnd()?.nativeElement;
      if (end) {
        requestAnimationFrame(() => end.scrollIntoView({ block: 'end', behavior: 'smooth' }));
      }
    });
  }

  protected toneOf(speakerLabel: string, speakers: readonly string[]): string {
    const index = speakers.indexOf(speakerLabel);
    return `tone-${Math.max(0, index) % SPEAKER_TONES}`;
  }

  protected async goLive(): Promise<void> {
    this.telegram.tap();
    this.recorder.discard();
    // Started before anything else is awaited, while the tap still counts as a gesture.
    const started = this.live.start(this.sessionId(), () => {
      this.telegram.notify('error');
      void this.store.setStreamingLive(false);
    });
    void this.store.setStreamingLive(true);
    await started;

    if (!this.live.isActive()) {
      // Refused or no microphone: the reason is shown; pick up whatever state the session is in.
      this.telegram.notify('error');
      await this.store.setStreamingLive(false);
    }
  }

  protected async stopLive(): Promise<void> {
    this.telegram.tap();
    const saved = await this.live.stop();
    this.telegram.notify(saved ? 'success' : 'error');
    await this.store.setStreamingLive(false);
  }

  protected async record(): Promise<void> {
    this.telegram.tap();
    await this.recorder.start();
  }

  protected stop(): void {
    this.telegram.notify('success');
    this.recorder.stop();
  }

  protected discard(): void {
    this.telegram.tap();
    this.recorder.discard();
  }

  protected async send(): Promise<void> {
    const recording = this.recorder.recording();
    if (!recording) {
      return;
    }

    this.telegram.tap();
    const outcome = await this.store.upload(recording);
    if (outcome === 'ready') {
      this.telegram.notify('success');
      this.recorder.discard();
    } else {
      // Keep the recording, so it can be sent again without talking it all over.
      this.telegram.notify('error');
    }
  }

  protected async backToList(): Promise<void> {
    this.telegram.tap();
    await this.router.navigate(['/conversations'], { replaceUrl: true });
  }
}

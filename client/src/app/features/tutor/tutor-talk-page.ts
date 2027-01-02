import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  effect,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { Router } from '@angular/router';
import { TelegramService } from '../../core/telegram/telegram.service';
import { TOPIC_LABELS, TutorPhase, formatTimeLeft } from '../../domain/models/tutor.model';
import { EmptyState } from '../../shared/ui/empty-state/empty-state';
import { Spinner } from '../../shared/ui/spinner/spinner';
import { ShellStore } from '../shell/state/shell.store';
import { TutorTalkStore } from './state/tutor-talk.store';

const PHASES: Record<TutorPhase, { icon: string; title: string; note: string }> = {
  Listening: { icon: '👂', title: 'Listening', note: 'Your turn - speak English.' },
  Thinking: { icon: '💭', title: 'Thinking…', note: 'The tutor is getting an answer ready.' },
  Speaking: { icon: '🗣️', title: 'Speaking', note: 'Listen. Press Interrupt to stop the tutor.' },
};

/** Talking with the tutor: one button to talk, whose turn it is, and what was said. */
@Component({
  selector: 'lh-tutor-talk-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmptyState, Spinner],
  providers: [TutorTalkStore],
  templateUrl: './tutor-talk-page.html',
  styleUrl: './tutor-pages.scss',
})
export default class TutorTalkPage {
  /** Bound from the `/tutor/:sessionId` route. */
  readonly sessionId = input.required<string>();

  private readonly router = inject(Router);
  private readonly telegram = inject(TelegramService);
  private readonly end = viewChild<ElementRef<HTMLElement>>('end');
  private readonly inRussian = signal<ReadonlySet<string>>(new Set());

  protected readonly store = inject(TutorTalkStore);
  protected readonly topics = TOPIC_LABELS;
  protected readonly formatTimeLeft = formatTimeLeft;
  protected readonly cue = computed(() => {
    const phase = this.store.phase();
    return phase === 'Speaking' && this.store.hasHeadphones()
      ? { ...PHASES[phase], note: 'Just start talking to interrupt.' }
      : PHASES[phase];
  });

  constructor() {
    inject(ShellStore).setChrome('Talk', true, '/tutor');

    effect(() => {
      void this.store.load(this.sessionId());
    });

    // Keep the newest words in view while talking.
    effect(() => {
      this.store.turns();
      this.store.hearing();
      this.store.speaking();
      const end = this.end()?.nativeElement;
      if (end && this.store.isActive()) {
        requestAnimationFrame(() => end.scrollIntoView({ block: 'end', behavior: 'smooth' }));
      }
    });
  }

  protected talk(): void {
    this.telegram.tap();
    void this.store.start();
  }

  protected interrupt(): void {
    this.telegram.tap();
    this.store.interrupt();
  }

  protected toggleHeadphones(event: Event): void {
    this.store.useHeadphones((event.target as HTMLInputElement).checked);
  }

  protected stop(): void {
    this.telegram.tap();
    void this.store.end();
  }

  protected isRussian(key: string): boolean {
    return this.inRussian().has(key);
  }

  protected toggleRussian(key: string): void {
    this.inRussian.update((keys) => {
      const next = new Set(keys);
      if (!next.delete(key)) {
        next.add(key);
      }
      return next;
    });
  }

  protected async back(): Promise<void> {
    await this.router.navigate(['/tutor'], { replaceUrl: true });
  }
}

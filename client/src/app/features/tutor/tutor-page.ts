import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Router } from '@angular/router';
import { TelegramService } from '../../core/telegram/telegram.service';
import { TOPIC_LABELS, TutorTopic, formatTimeLeft } from '../../domain/models/tutor.model';
import { EmptyState } from '../../shared/ui/empty-state/empty-state';
import { Spinner } from '../../shared/ui/spinner/spinner';
import { ShellStore } from '../shell/state/shell.store';
import { TutorOverviewStore } from './state/tutor-overview.store';

/** Pick what to talk about, or go on with an earlier conversation. */
@Component({
  selector: 'lh-tutor-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, EmptyState, Spinner],
  providers: [TutorOverviewStore],
  templateUrl: './tutor-page.html',
  styleUrl: './tutor-pages.scss',
})
export default class TutorPage {
  private readonly router = inject(Router);
  private readonly telegram = inject(TelegramService);

  protected readonly store = inject(TutorOverviewStore);
  protected readonly topics = TOPIC_LABELS;
  protected readonly formatTimeLeft = formatTimeLeft;

  constructor() {
    inject(ShellStore).setChrome('Tutor', true, '/');
    void this.store.load();
  }

  protected async start(topic: TutorTopic): Promise<void> {
    this.telegram.tap();
    const sessionId = await this.store.start(topic);
    if (sessionId) {
      await this.router.navigate(['/tutor', sessionId]);
    }
  }

  protected async open(sessionId: string): Promise<void> {
    this.telegram.tap();
    await this.router.navigate(['/tutor', sessionId]);
  }

  protected retry(): void {
    void this.store.load();
  }
}

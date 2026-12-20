import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { Router } from '@angular/router';
import { LoadLearnerProfileUseCase } from '../../application/learner/load-learner-profile.use-case';
import { LearnerStore } from '../../core/state/learner.store';
import { TelegramService } from '../../core/telegram/telegram.service';
import { ConversationSummary } from '../../domain/models/conversation.model';
import { EmptyState } from '../../shared/ui/empty-state/empty-state';
import { Spinner } from '../../shared/ui/spinner/spinner';
import { ShellStore } from '../shell/state/shell.store';
import { STATUS_LABELS, loadLearnerIfNeeded } from './conversation-status';
import { ConversationListStore } from './state/conversation-list.store';

/** The learner's conversation practices, newest first, and the way to start a new one. */
@Component({
  selector: 'lh-conversation-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, EmptyState, Spinner],
  providers: [ConversationListStore],
  templateUrl: './conversation-list-page.html',
  styleUrls: ['./conversation-pages.scss', './conversation-list-page.scss'],
})
export default class ConversationListPage {
  private readonly router = inject(Router);
  private readonly telegram = inject(TelegramService);
  private readonly learner = inject(LearnerStore);

  protected readonly store = inject(ConversationListStore);
  protected readonly statusLabels = STATUS_LABELS;

  private readonly myId = computed(() => this.learner.profile()?.id);

  constructor() {
    inject(ShellStore).setChrome('Conversations', false);
    loadLearnerIfNeeded(this.learner, inject(LoadLearnerProfileUseCase));
    void this.store.load();
  }

  /** "Anna, Bob" - everyone in the conversation except the viewer. */
  protected partnersOf(session: ConversationSummary): string {
    const others = session.participants.filter((participant) => participant.user.id !== this.myId());
    return others.map((participant) => participant.user.firstName).join(', ') || 'Just you';
  }

  protected async create(): Promise<void> {
    this.telegram.tap();
    await this.router.navigate(['/conversations', 'new']);
  }

  protected async open(session: ConversationSummary): Promise<void> {
    this.telegram.tap();
    await this.router.navigate(['/conversations', session.id]);
  }
}

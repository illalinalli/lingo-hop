import { Injectable, computed, inject, signal } from '@angular/core';
import { ListConversationsUseCase } from '../../../application/conversations/list-conversations.use-case';
import { ConversationSummary } from '../../../domain/models/conversation.model';

/** State for the conversation list: the sessions and whether they have arrived. */
@Injectable()
export class ConversationListStore {
  private readonly listConversations = inject(ListConversationsUseCase);

  private readonly sessionsState = signal<readonly ConversationSummary[]>([]);
  private readonly loadingState = signal(true);
  private readonly failedState = signal(false);

  readonly sessions = this.sessionsState.asReadonly();
  readonly isLoading = this.loadingState.asReadonly();
  readonly hasFailed = this.failedState.asReadonly();
  readonly isEmpty = computed(() => !this.loadingState() && !this.failedState() && this.sessionsState().length === 0);

  async load(): Promise<void> {
    this.loadingState.set(true);
    this.failedState.set(false);
    try {
      this.sessionsState.set(await this.listConversations.execute());
    } catch {
      // Already surfaced by the HTTP error interceptor.
      this.failedState.set(true);
    } finally {
      this.loadingState.set(false);
    }
  }
}

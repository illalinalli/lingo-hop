import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { ConversationSummary } from '../../domain/models/conversation.model';
import { ConversationRepository } from '../../domain/ports/conversation.repository';

/** Conversations the learner takes part in, newest first. */
@Injectable({ providedIn: 'root' })
export class ListConversationsUseCase {
  private readonly conversations = inject(ConversationRepository);

  execute(): Promise<readonly ConversationSummary[]> {
    return firstValueFrom(this.conversations.list());
  }
}

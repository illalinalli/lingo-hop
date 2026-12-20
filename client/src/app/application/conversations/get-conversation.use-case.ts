import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Conversation } from '../../domain/models/conversation.model';
import { ConversationRepository } from '../../domain/ports/conversation.repository';

/** One conversation with its participants and transcript. */
@Injectable({ providedIn: 'root' })
export class GetConversationUseCase {
  private readonly conversations = inject(ConversationRepository);

  execute(sessionId: string): Promise<Conversation> {
    return firstValueFrom(this.conversations.get(sessionId));
  }
}

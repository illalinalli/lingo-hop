import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  Conversation,
  MAX_INVITED_FRIENDS,
  MIN_INVITED_FRIENDS,
} from '../../domain/models/conversation.model';
import { ConversationRepository } from '../../domain/ports/conversation.repository';

/** Opens a conversation practice with 1 to 3 friends. */
@Injectable({ providedIn: 'root' })
export class CreateConversationUseCase {
  private readonly conversations = inject(ConversationRepository);

  execute(friendIds: readonly string[]): Promise<Conversation> {
    const unique = [...new Set(friendIds)];
    if (unique.length < MIN_INVITED_FRIENDS || unique.length > MAX_INVITED_FRIENDS) {
      return Promise.reject(
        new RangeError(`Pick between ${MIN_INVITED_FRIENDS} and ${MAX_INVITED_FRIENDS} friends.`),
      );
    }

    return firstValueFrom(this.conversations.create(unique));
  }
}

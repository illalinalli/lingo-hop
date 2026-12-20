import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { UserSearchResult } from '../../domain/models/friend.model';
import { FriendRepository } from '../../domain/ports/friend.repository';

/**
 * Asks a learner to be friends. If they had already asked, the API accepts instead and the
 * returned relation is `Friend`.
 */
@Injectable({ providedIn: 'root' })
export class SendFriendRequestUseCase {
  private readonly friends = inject(FriendRepository);

  execute(userId: string): Promise<UserSearchResult> {
    return firstValueFrom(this.friends.sendRequest(userId));
  }
}

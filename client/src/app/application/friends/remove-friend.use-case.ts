import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { FriendRepository } from '../../domain/ports/friend.repository';

/** Ends a friendship; either side can send a new request later. */
@Injectable({ providedIn: 'root' })
export class RemoveFriendUseCase {
  private readonly friends = inject(FriendRepository);

  execute(userId: string): Promise<void> {
    return firstValueFrom(this.friends.removeFriend(userId));
  }
}

import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Friend } from '../../domain/models/friend.model';
import { FriendRepository } from '../../domain/ports/friend.repository';

/** Accepts or declines a friend request sent to the current learner. */
@Injectable({ providedIn: 'root' })
export class AnswerFriendRequestUseCase {
  private readonly friends = inject(FriendRepository);

  accept(requestId: string): Promise<Friend> {
    return firstValueFrom(this.friends.acceptRequest(requestId));
  }

  decline(requestId: string): Promise<void> {
    return firstValueFrom(this.friends.declineRequest(requestId));
  }
}

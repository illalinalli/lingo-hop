import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { TelegramService } from '../../core/telegram/telegram.service';
import { Friend, isFriendInvite } from '../../domain/models/friend.model';
import { FriendRepository } from '../../domain/ports/friend.repository';

/**
 * Run once at launch: if the mini app was opened from a friend's invite link, the two
 * learners become friends. The API reads the inviter from the signed launch payload.
 */
@Injectable({ providedIn: 'root' })
export class AcceptFriendInviteUseCase {
  private readonly friends = inject(FriendRepository);
  private readonly telegram = inject(TelegramService);

  private handled = false;

  /** @returns the new friend, or `undefined` when this launch did not come from an invite. */
  async execute(): Promise<Friend | undefined> {
    if (this.handled || !isFriendInvite(this.telegram.startParam)) {
      return undefined;
    }

    this.handled = true;
    return firstValueFrom(this.friends.acceptInvite());
  }
}

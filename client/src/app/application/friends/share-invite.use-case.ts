import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { TelegramService } from '../../core/telegram/telegram.service';
import { FriendInvite } from '../../domain/models/friend.model';
import { FriendRepository } from '../../domain/ports/friend.repository';

/**
 * "Invite to LingoHop": fetches the learner's personal mini app link
 * (`startapp=friend_<invite code>`) and hands it to Telegram's share sheet. Can also swap the
 * code for a new one when an old link should stop working.
 */
@Injectable({ providedIn: 'root' })
export class ShareInviteUseCase {
  private readonly friends = inject(FriendRepository);
  private readonly telegram = inject(TelegramService);

  /** The link only changes when regenerated here, so it is fetched once. */
  private invite: FriendInvite | undefined;

  /** Replaces the invite code; every link shared before stops working. */
  async regenerate(): Promise<FriendInvite> {
    this.invite = await firstValueFrom(this.friends.regenerateInvite());
    return this.invite;
  }

  async execute(): Promise<'telegram' | 'shared' | 'copied' | 'failed'> {
    this.invite ??= await firstValueFrom(this.friends.getInvite());

    return this.telegram.shareLink(
      this.invite.url,
      'Learn words with me on LingoHop 🐰 - open the link and we will be friends there.',
    );
  }
}

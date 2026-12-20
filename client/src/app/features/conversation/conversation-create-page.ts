import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Router } from '@angular/router';
import { TelegramService } from '../../core/telegram/telegram.service';
import { MAX_INVITED_FRIENDS } from '../../domain/models/conversation.model';
import { Friend } from '../../domain/models/friend.model';
import { EmptyState } from '../../shared/ui/empty-state/empty-state';
import { Spinner } from '../../shared/ui/spinner/spinner';
import { PersonRow } from '../friends/ui/person-row/person-row';
import { ShellStore } from '../shell/state/shell.store';
import { ConversationCreateStore } from './state/conversation-create.store';

/** Pick the friends to talk with, then open the conversation. */
@Component({
  selector: 'lh-conversation-create-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmptyState, PersonRow, Spinner],
  providers: [ConversationCreateStore],
  templateUrl: './conversation-create-page.html',
  styleUrls: ['./conversation-pages.scss', './conversation-create-page.scss'],
})
export default class ConversationCreatePage {
  private readonly router = inject(Router);
  private readonly telegram = inject(TelegramService);

  protected readonly store = inject(ConversationCreateStore);
  protected readonly maxFriends = MAX_INVITED_FRIENDS;

  constructor() {
    inject(ShellStore).setChrome('New conversation', true, '/conversations');
    void this.store.load();
  }

  protected toggle(friend: Friend): void {
    if (this.store.toggle(friend.user.id)) {
      this.telegram.tap();
    } else {
      this.telegram.notify('warning');
    }
  }

  protected async start(): Promise<void> {
    this.telegram.tap();
    const conversation = await this.store.start();
    if (conversation) {
      this.telegram.notify('success');
      // Replace, so Back from the session goes to the list rather than to this picker.
      await this.router.navigate(['/conversations', conversation.id], { replaceUrl: true });
    }
  }

  protected async findFriends(): Promise<void> {
    this.telegram.tap();
    await this.router.navigate(['/friends']);
  }
}

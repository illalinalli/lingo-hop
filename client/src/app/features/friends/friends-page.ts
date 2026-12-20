import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { TelegramService } from '../../core/telegram/telegram.service';
import { Friend, FriendRequest, UserSearchResult } from '../../domain/models/friend.model';
import { Spinner } from '../../shared/ui/spinner/spinner';
import { ShellStore } from '../shell/state/shell.store';
import { FriendsStore } from './state/friends.store';
import { PersonRow } from './ui/person-row/person-row';

/** How long a "Remove?" button stays armed before it resets. */
const REMOVE_ARM_MS = 3000;

/**
 * Friends: invite people from Telegram, find learners already here, answer requests and
 * manage the list.
 */
@Component({
  selector: 'lh-friends-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [PersonRow, Spinner],
  providers: [FriendsStore],
  templateUrl: './friends-page.html',
  styleUrl: './friends-page.scss',
})
export default class FriendsPage {
  private readonly telegram = inject(TelegramService);

  protected readonly store = inject(FriendsStore);

  /** User id whose "Remove" was tapped once; a second tap removes. */
  protected readonly armedRemoval = signal<string | null>(null);

  /** "Reset link" was tapped once; a second tap issues a new invite code. */
  protected readonly armedReset = signal(false);
  private disarmTimer: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    inject(ShellStore).setChrome('Friends', false);
    inject(DestroyRef).onDestroy(() => clearTimeout(this.disarmTimer));
    void this.store.load();
  }

  protected onQuery(event: Event): void {
    this.store.setQuery((event.target as HTMLInputElement).value);
  }

  protected clear(): void {
    this.telegram.tap();
    this.store.clearQuery();
  }

  protected invite(): void {
    this.telegram.tap();
    void this.store.invite();
  }

  /** Same two-tap confirm as Remove: resetting breaks every link already sent. */
  protected resetInvite(): void {
    clearTimeout(this.disarmTimer);

    this.armedRemoval.set(null);

    if (!this.armedReset()) {
      this.telegram.notify('warning');
      this.armedReset.set(true);
      this.disarmTimer = setTimeout(() => this.armedReset.set(false), REMOVE_ARM_MS);
      return;
    }

    this.armedReset.set(false);
    this.telegram.tap();
    void this.store.resetInvite();
  }

  protected add(result: UserSearchResult): void {
    this.telegram.tap();
    void this.store.add(result.user);
  }

  protected acceptFromSearch(result: UserSearchResult): void {
    this.telegram.notify('success');
    void this.store.acceptFromSearch(result);
  }

  protected accept(request: FriendRequest): void {
    this.telegram.notify('success');
    void this.store.accept(request);
  }

  protected decline(request: FriendRequest): void {
    this.telegram.tap();
    void this.store.decline(request);
  }

  /** First tap arms the button, the second one removes. Avoids a native confirm dialog. */
  protected remove(friend: Friend): void {
    clearTimeout(this.disarmTimer);
    this.armedReset.set(false);

    if (this.armedRemoval() !== friend.user.id) {
      this.telegram.notify('warning');
      this.armedRemoval.set(friend.user.id);
      this.disarmTimer = setTimeout(() => this.armedRemoval.set(null), REMOVE_ARM_MS);
      return;
    }

    this.armedRemoval.set(null);
    this.telegram.tap();
    void this.store.remove(friend.user);
  }
}

import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  untracked,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterOutlet } from '@angular/router';
import { filter, map, startWith } from 'rxjs';
import { AcceptFriendInviteUseCase } from '../../application/friends/accept-friend-invite.use-case';
import { ToastService } from '../../core/notifications/toast.service';
import { LearnerStore } from '../../core/state/learner.store';
import { TelegramService } from '../../core/telegram/telegram.service';
import { ToastHost } from '../../shared/ui/toast-host/toast-host';
import { ShellStore } from './state/shell.store';

interface NavTab {
  readonly path: string;
  readonly label: string;
  readonly icon: string;
}

/**
 * The phone frame from the design: a header, the routed screen, and the bottom tab bar.
 * Also bridges Telegram's native back button to the Angular router.
 */
@Component({
  selector: 'lh-app-shell',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet, RouterLink, ToastHost],
  templateUrl: './app-shell.html',
  styleUrl: './app-shell.scss',
})
export class AppShell {
  private readonly router = inject(Router);
  private readonly telegram = inject(TelegramService);
  private readonly shell = inject(ShellStore);
  private readonly toasts = inject(ToastService);
  private readonly acceptFriendInvite = inject(AcceptFriendInviteUseCase);

  protected readonly title = this.shell.title;
  protected readonly canGoBack = this.shell.canGoBack;

  protected readonly tabs: readonly NavTab[] = [
    { path: '/', label: 'Home', icon: '🏠' },
    { path: '/decks', label: 'Decks', icon: '🗂️' },
    { path: '/friends', label: 'Friends', icon: '👥' },
    { path: '/conversations', label: 'Talk', icon: '🎙️' },
    { path: '/profile', label: 'Profile', icon: '📈' },
  ];

  private readonly url = toSignal(
    this.router.events.pipe(
      filter((event): event is NavigationEnd => event instanceof NavigationEnd),
      map((event) => event.urlAfterRedirects),
      startWith(this.router.url),
    ),
    { initialValue: this.router.url },
  );

  /** A tab is active for its own URL and any detail screen below it. */
  protected readonly activeTab = computed(() => {
    const url = this.url().split('?')[0];
    if (url.startsWith('/decks')) {
      return '/decks';
    }
    if (url.startsWith('/friends')) {
      return '/friends';
    }
    if (url.startsWith('/conversations')) {
      return '/conversations';
    }
    if (url.startsWith('/profile')) {
      return '/profile';
    }
    return '/';
  });

  private readonly onTelegramBack = () => void this.goBack();

  constructor() {
    this.telegram.initialise();
    this.telegram.showBackButton(this.onTelegramBack);

    inject(DestroyRef).onDestroy(() => this.telegram.hideBackButton(this.onTelegramBack));

    // Opened from a friend's invite link: befriend them once the learner exists. Waiting for the
    // profile matters for brand-new learners, whose first request is what registers them.
    const learner = inject(LearnerStore);
    const inviteWatcher = effect(() => {
      if (learner.isLoaded()) {
        inviteWatcher.destroy();
        void untracked(() => this.acceptInvite());
      }
    });
  }

  private async acceptInvite(): Promise<void> {
    try {
      const friend = await this.acceptFriendInvite.execute();
      if (friend) {
        this.telegram.notify('success');
        this.toasts.success(`You and ${friend.user.firstName} are now friends 🎉`);
        await this.router.navigateByUrl('/friends');
      }
    } catch {
      // Reported by the HTTP error interceptor (for example, opening your own link).
    }
  }

  protected async goBack(): Promise<void> {
    this.telegram.tap();

    // Detail screens sit under a tab; going to the page they set (Home by default) keeps the mini app from
    // dead-ending when it was opened straight onto a detail URL.
    if (this.canGoBack()) {
      await this.router.navigateByUrl(this.shell.backTo());
    }
  }

  protected onTabTap(): void {
    this.telegram.tap();
  }
}

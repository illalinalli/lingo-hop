import { Injectable, computed, inject, signal } from '@angular/core';
import { AnswerFriendRequestUseCase } from '../../../application/friends/answer-friend-request.use-case';
import { LoadFriendsUseCase } from '../../../application/friends/load-friends.use-case';
import { RemoveFriendUseCase } from '../../../application/friends/remove-friend.use-case';
import { SearchUsersUseCase } from '../../../application/friends/search-users.use-case';
import { SendFriendRequestUseCase } from '../../../application/friends/send-friend-request.use-case';
import { ShareInviteUseCase } from '../../../application/friends/share-invite.use-case';
import { ToastService } from '../../../core/notifications/toast.service';
import {
  FriendRequest,
  FriendsOverview,
  MIN_SEARCH_LENGTH,
  UserSearchResult,
  UserSummary,
  normaliseSearchQuery,
} from '../../../domain/models/friend.model';

/** Wait this long after the last keystroke before searching. */
const SEARCH_DEBOUNCE_MS = 300;

const EMPTY_OVERVIEW: FriendsOverview = { friends: [], incomingRequests: [], outgoingRequests: [] };

/** State for the friends screen: the lists, the search box and the buttons in flight. */
@Injectable()
export class FriendsStore {
  private readonly loadFriends = inject(LoadFriendsUseCase);
  private readonly searchUsers = inject(SearchUsersUseCase);
  private readonly sendRequest = inject(SendFriendRequestUseCase);
  private readonly answerRequest = inject(AnswerFriendRequestUseCase);
  private readonly removeFriendUseCase = inject(RemoveFriendUseCase);
  private readonly shareInvite = inject(ShareInviteUseCase);
  private readonly toasts = inject(ToastService);

  private readonly overviewState = signal<FriendsOverview>(EMPTY_OVERVIEW);
  private readonly loadingState = signal(true);
  private readonly queryState = signal('');
  private readonly resultsState = signal<readonly UserSearchResult[]>([]);
  private readonly searchingState = signal(false);
  /** The query the current results belong to, so "nobody found" never flashes for a stale one. */
  private readonly searchedState = signal('');
  private readonly busyState = signal<ReadonlySet<string>>(new Set());
  private readonly invitingState = signal(false);

  private searchTimer: ReturnType<typeof setTimeout> | undefined;
  private searchSequence = 0;

  readonly friends = computed(() => this.overviewState().friends);
  readonly incomingRequests = computed(() => this.overviewState().incomingRequests);
  readonly outgoingRequests = computed(() => this.overviewState().outgoingRequests);
  readonly isLoading = this.loadingState.asReadonly();
  readonly query = this.queryState.asReadonly();
  readonly results = this.resultsState.asReadonly();
  readonly isSearching = this.searchingState.asReadonly();
  readonly isInviting = this.invitingState.asReadonly();

  /** The box has text, but not enough to search with. */
  readonly queryTooShort = computed(() => {
    const length = normaliseSearchQuery(this.queryState()).length;
    return length > 0 && length < MIN_SEARCH_LENGTH;
  });

  readonly showResults = computed(() => normaliseSearchQuery(this.queryState()).length >= MIN_SEARCH_LENGTH);

  readonly nobodyFound = computed(
    () =>
      this.showResults() &&
      !this.searchingState() &&
      this.searchedState() === normaliseSearchQuery(this.queryState()) &&
      this.resultsState().length === 0,
  );

  readonly hasNoFriendsYet = computed(
    () =>
      !this.loadingState() &&
      this.friends().length === 0 &&
      this.incomingRequests().length === 0 &&
      this.outgoingRequests().length === 0,
  );

  isBusy(id: string): boolean {
    return this.busyState().has(id);
  }

  async load(): Promise<void> {
    try {
      this.overviewState.set(await this.loadFriends.execute());
    } catch {
      // Already surfaced by the HTTP error interceptor.
    } finally {
      this.loadingState.set(false);
    }
  }

  /** Called on every keystroke; the search itself runs once typing pauses. */
  setQuery(query: string): void {
    this.queryState.set(query);
    clearTimeout(this.searchTimer);

    const text = normaliseSearchQuery(query);
    if (text.length < MIN_SEARCH_LENGTH) {
      this.searchSequence++;
      this.resultsState.set([]);
      this.searchedState.set('');
      this.searchingState.set(false);
      return;
    }

    this.searchingState.set(true);
    this.searchTimer = setTimeout(() => void this.runSearch(text), SEARCH_DEBOUNCE_MS);
  }

  clearQuery(): void {
    this.setQuery('');
  }

  async add(user: UserSummary): Promise<void> {
    await this.whileBusy(user.id, async () => {
      const result = await this.sendRequest.execute(user.id);
      this.replaceResult(result);
      this.toasts.success(
        result.relation === 'Friend'
          ? `You and ${user.firstName} are now friends`
          : `Friend request sent to ${user.firstName}`,
      );
      await this.load();
    });
  }

  async accept(request: FriendRequest): Promise<void> {
    await this.whileBusy(request.id, async () => {
      await this.answerRequest.accept(request.id);
      this.toasts.success(`You and ${request.user.firstName} are now friends`);
      this.updateResultRelation(request.user.id, 'Friend');
      await this.load();
    });
  }

  /** Accept straight from a search result whose person already asked. */
  async acceptFromSearch(result: UserSearchResult): Promise<void> {
    if (result.friendshipId) {
      await this.accept({ id: result.friendshipId, user: result.user, createdAtUtc: new Date() });
    }
  }

  async decline(request: FriendRequest): Promise<void> {
    await this.whileBusy(request.id, async () => {
      await this.answerRequest.decline(request.id);
      this.updateResultRelation(request.user.id, 'None');
      await this.load();
    });
  }

  async remove(user: UserSummary): Promise<void> {
    await this.whileBusy(user.id, async () => {
      await this.removeFriendUseCase.execute(user.id);
      this.toasts.show(`${user.firstName} was removed from your friends`);
      this.updateResultRelation(user.id, 'None');
      await this.load();
    });
  }

  async invite(): Promise<void> {
    if (this.invitingState()) {
      return;
    }

    this.invitingState.set(true);
    try {
      const outcome = await this.shareInvite.execute();
      if (outcome === 'copied') {
        this.toasts.success('Invite link copied - paste it to a friend');
      } else if (outcome === 'failed') {
        this.toasts.error('Could not share the invite link.');
      }
    } catch {
      // Reported by the HTTP error interceptor.
    } finally {
      this.invitingState.set(false);
    }
  }

  /** Swaps the invite code, so links shared before stop working. */
  async resetInvite(): Promise<void> {
    if (this.invitingState()) {
      return;
    }

    this.invitingState.set(true);
    try {
      await this.shareInvite.regenerate();
      this.toasts.success('New invite link ready - old links no longer work');
    } catch {
      // Reported by the HTTP error interceptor.
    } finally {
      this.invitingState.set(false);
    }
  }

  private async runSearch(text: string): Promise<void> {
    const sequence = ++this.searchSequence;
    try {
      const results = await this.searchUsers.execute(text);
      if (sequence === this.searchSequence) {
        this.resultsState.set(results);
        this.searchedState.set(text);
      }
    } catch {
      // Reported by the HTTP error interceptor.
    } finally {
      if (sequence === this.searchSequence) {
        this.searchingState.set(false);
      }
    }
  }

  private replaceResult(updated: UserSearchResult): void {
    this.resultsState.update((results) =>
      results.map((result) => (result.user.id === updated.user.id ? updated : result)),
    );
  }

  private updateResultRelation(userId: string, relation: UserSearchResult['relation']): void {
    this.resultsState.update((results) =>
      results.map((result) =>
        result.user.id === userId
          ? { ...result, relation, friendshipId: relation === 'None' ? undefined : result.friendshipId }
          : result,
      ),
    );
  }

  private async whileBusy(id: string, action: () => Promise<void>): Promise<void> {
    if (this.isBusy(id)) {
      return;
    }

    this.busyState.update((busy) => new Set(busy).add(id));
    try {
      await action();
    } catch {
      // Reported by the HTTP error interceptor.
    } finally {
      this.busyState.update((busy) => {
        const next = new Set(busy);
        next.delete(id);
        return next;
      });
    }
  }
}

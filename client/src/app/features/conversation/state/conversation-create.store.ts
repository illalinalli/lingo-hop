import { Injectable, computed, inject, signal } from '@angular/core';
import { CreateConversationUseCase } from '../../../application/conversations/create-conversation.use-case';
import { LoadFriendsUseCase } from '../../../application/friends/load-friends.use-case';
import {
  Conversation,
  MAX_INVITED_FRIENDS,
  MIN_INVITED_FRIENDS,
} from '../../../domain/models/conversation.model';
import { Friend } from '../../../domain/models/friend.model';

/** State for picking the friends to talk with. */
@Injectable()
export class ConversationCreateStore {
  private readonly loadFriends = inject(LoadFriendsUseCase);
  private readonly createConversation = inject(CreateConversationUseCase);

  private readonly friendsState = signal<readonly Friend[]>([]);
  private readonly loadingState = signal(true);
  private readonly selectedState = signal<ReadonlySet<string>>(new Set());
  private readonly creatingState = signal(false);

  readonly friends = this.friendsState.asReadonly();
  readonly isLoading = this.loadingState.asReadonly();
  readonly isCreating = this.creatingState.asReadonly();
  readonly selectedCount = computed(() => this.selectedState().size);
  readonly isFull = computed(() => this.selectedState().size >= MAX_INVITED_FRIENDS);
  readonly hasNoFriends = computed(() => !this.loadingState() && this.friendsState().length === 0);
  readonly canStart = computed(
    () =>
      !this.creatingState() &&
      this.selectedState().size >= MIN_INVITED_FRIENDS &&
      this.selectedState().size <= MAX_INVITED_FRIENDS,
  );

  isSelected(userId: string): boolean {
    return this.selectedState().has(userId);
  }

  async load(): Promise<void> {
    try {
      this.friendsState.set((await this.loadFriends.execute()).friends);
    } catch {
      // Already surfaced by the HTTP error interceptor.
    } finally {
      this.loadingState.set(false);
    }
  }

  /** Picks or unpicks a friend; picking beyond the limit is ignored. */
  toggle(userId: string): boolean {
    const selected = this.selectedState();
    if (!selected.has(userId) && selected.size >= MAX_INVITED_FRIENDS) {
      return false;
    }

    this.selectedState.update((current) => {
      const next = new Set(current);
      if (!next.delete(userId)) {
        next.add(userId);
      }
      return next;
    });
    return true;
  }

  /** Opens the conversation; `null` when it could not be created. */
  async start(): Promise<Conversation | null> {
    if (!this.canStart()) {
      return null;
    }

    this.creatingState.set(true);
    try {
      return await this.createConversation.execute([...this.selectedState()]);
    } catch {
      // Reported by the HTTP error interceptor.
      return null;
    } finally {
      this.creatingState.set(false);
    }
  }
}

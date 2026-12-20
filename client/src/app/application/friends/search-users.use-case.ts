import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  MIN_SEARCH_LENGTH,
  UserSearchResult,
  normaliseSearchQuery,
} from '../../domain/models/friend.model';
import { FriendRepository } from '../../domain/ports/friend.repository';

/** Finds other learners by @username, Telegram id or name. Too-short queries find nobody. */
@Injectable({ providedIn: 'root' })
export class SearchUsersUseCase {
  private readonly friends = inject(FriendRepository);

  async execute(query: string): Promise<readonly UserSearchResult[]> {
    const text = normaliseSearchQuery(query);
    if (text.length < MIN_SEARCH_LENGTH) {
      return [];
    }
    return firstValueFrom(this.friends.search(text));
  }
}

import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { FriendsOverview } from '../../domain/models/friend.model';
import { FriendRepository } from '../../domain/ports/friend.repository';

/** Friends plus the incoming and outgoing requests still waiting. */
@Injectable({ providedIn: 'root' })
export class LoadFriendsUseCase {
  private readonly friends = inject(FriendRepository);

  execute(): Promise<FriendsOverview> {
    return firstValueFrom(this.friends.overview());
  }
}

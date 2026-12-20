import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import {
  Friend,
  FriendInvite,
  FriendsOverview,
  UserSearchResult,
} from '../../domain/models/friend.model';
import { FriendRepository } from '../../domain/ports/friend.repository';
import {
  FriendDto,
  FriendInviteDto,
  FriendsOverviewDto,
  SendFriendRequestDto,
  UserSearchResultDto,
} from '../dto/api.dto';
import { toFriend, toFriendsOverview, toUserSearchResult } from '../mappers/api.mapper';
import { apiRoutes } from './api-routes';

/** HTTP adapter for {@link FriendRepository}. */
@Injectable()
export class HttpFriendRepository extends FriendRepository {
  private readonly http = inject(HttpClient);
  private readonly routes = apiRoutes();

  search(query: string): Observable<readonly UserSearchResult[]> {
    return this.http
      .get<UserSearchResultDto[]>(this.routes.userSearch, { params: { q: query } })
      .pipe(map((results) => results.map(toUserSearchResult)));
  }

  overview(): Observable<FriendsOverview> {
    return this.http.get<FriendsOverviewDto>(this.routes.friends).pipe(map(toFriendsOverview));
  }

  sendRequest(userId: string): Observable<UserSearchResult> {
    const body: SendFriendRequestDto = { userId };
    return this.http
      .post<UserSearchResultDto>(this.routes.friendRequests, body)
      .pipe(map(toUserSearchResult));
  }

  acceptRequest(requestId: string): Observable<Friend> {
    return this.http
      .post<FriendDto>(this.routes.friendRequestAccept(requestId), {})
      .pipe(map(toFriend));
  }

  declineRequest(requestId: string): Observable<void> {
    return this.http.post<void>(this.routes.friendRequestDecline(requestId), {});
  }

  removeFriend(userId: string): Observable<void> {
    return this.http.delete<void>(this.routes.friend(userId));
  }

  getInvite(): Observable<FriendInvite> {
    return this.http.get<FriendInviteDto>(this.routes.friendInvite);
  }

  regenerateInvite(): Observable<FriendInvite> {
    return this.http.post<FriendInviteDto>(this.routes.friendInviteRegenerate, {});
  }

  acceptInvite(): Observable<Friend> {
    return this.http.post<FriendDto>(this.routes.friendInviteAccept, {}).pipe(map(toFriend));
  }
}

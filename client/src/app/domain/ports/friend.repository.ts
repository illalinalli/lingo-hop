import { Observable } from 'rxjs';
import {
  Friend,
  FriendInvite,
  FriendsOverview,
  UserSearchResult,
} from '../models/friend.model';

/** Port for friends, friend requests, learner search and invite links. */
export abstract class FriendRepository {
  /** Other learners matching @username, Telegram id or name. At most 20. */
  abstract search(query: string): Observable<readonly UserSearchResult[]>;

  abstract overview(): Observable<FriendsOverview>;

  /** Sends a request, or accepts theirs if they already asked - see `relation`. */
  abstract sendRequest(userId: string): Observable<UserSearchResult>;

  abstract acceptRequest(requestId: string): Observable<Friend>;

  abstract declineRequest(requestId: string): Observable<void>;

  abstract removeFriend(userId: string): Observable<void>;

  abstract getInvite(): Observable<FriendInvite>;

  /** Issues a new invite code; links shared before stop working. */
  abstract regenerateInvite(): Observable<FriendInvite>;

  /** Befriends whoever shared the invite link this launch came from. */
  abstract acceptInvite(): Observable<Friend>;
}

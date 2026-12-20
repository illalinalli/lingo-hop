/** Another learner, as shown in search results and friend lists. */
export interface UserSummary {
  readonly id: string;
  readonly displayName: string;
  readonly firstName: string;
  readonly lastName?: string;
  readonly username?: string;
}

/**
 * How another learner relates to the current one. A request the other person declined still
 * reads as `RequestSent`: refusals are never shown.
 */
export type FriendRelation = 'None' | 'Friend' | 'RequestSent' | 'RequestReceived';

export interface UserSearchResult {
  readonly user: UserSummary;
  readonly relation: FriendRelation;
  /** The friendship or request between the two learners, when there is one. */
  readonly friendshipId?: string;
}

export interface Friend {
  readonly friendshipId: string;
  readonly user: UserSummary;
  readonly createdAtUtc: Date;
}

export interface FriendRequest {
  readonly id: string;
  /** The other side: the sender of an incoming request, the recipient of an outgoing one. */
  readonly user: UserSummary;
  readonly createdAtUtc: Date;
}

export interface FriendsOverview {
  readonly friends: readonly Friend[];
  readonly incomingRequests: readonly FriendRequest[];
  readonly outgoingRequests: readonly FriendRequest[];
}

/** The current learner's personal "Invite to LingoHop" link. */
export interface FriendInvite {
  readonly url: string;
  readonly startParam: string;
}

/** The API refuses shorter search queries. */
export const MIN_SEARCH_LENGTH = 3;

/** `startapp` prefix of invite links: `friend_<inviter's random invite code>`. */
export const FRIEND_INVITE_PREFIX = 'friend_';

export function isFriendInvite(startParam: string | undefined): boolean {
  return !!startParam && startParam.startsWith(FRIEND_INVITE_PREFIX) && startParam.length > FRIEND_INVITE_PREFIX.length;
}

/** What a search query becomes before it is sent: trimmed, without a leading `@`. */
export function normaliseSearchQuery(query: string): string {
  return query.trim().replace(/^@+/, '').trim();
}

/** One or two letters for the avatar circle. */
export function initialsOf(user: UserSummary): string {
  const first = user.firstName.trim().charAt(0);
  const last = user.lastName?.trim().charAt(0) ?? '';
  return (first + last).toUpperCase() || '?';
}

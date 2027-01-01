import { inject } from '@angular/core';
import { APP_CONFIG } from '../../core/config/app-config';

/**
 * Builds absolute API URLs from the runtime-configured base. One place to change if the
 * API ever moves to a different prefix.
 */
export function apiRoutes() {
  const base = inject(APP_CONFIG).apiBaseUrl;

  return {
    me: `${base}/api/users/me`,
    dailyGoal: `${base}/api/users/me/daily-goal`,
    userSearch: `${base}/api/users/search`,

    friends: `${base}/api/friends`,
    friend: (userId: string) => `${base}/api/friends/${userId}`,
    friendRequests: `${base}/api/friends/requests`,
    friendRequestAccept: (requestId: string) => `${base}/api/friends/requests/${requestId}/accept`,
    friendRequestDecline: (requestId: string) => `${base}/api/friends/requests/${requestId}/decline`,
    friendInvite: `${base}/api/friends/invite`,
    friendInviteAccept: `${base}/api/friends/invite/accept`,
    friendInviteRegenerate: `${base}/api/friends/invite/regenerate`,

    conversations: `${base}/api/conversations`,
    conversation: (sessionId: string) => `${base}/api/conversations/${sessionId}`,
    conversationAudio: (sessionId: string) => `${base}/api/conversations/${sessionId}/audio`,
    liveConversationHub: (sessionId: string) =>
      `${base}/hubs/live-conversation?sessionId=${encodeURIComponent(sessionId)}`,

    tutor: `${base}/api/tutor`,
    tutorSessions: `${base}/api/tutor/sessions`,
    tutorSession: (sessionId: string) => `${base}/api/tutor/sessions/${sessionId}`,
    tutorHub: `${base}/hubs/tutor`,

    decks: `${base}/api/decks`,
    deck: (deckId: string) => `${base}/api/decks/${deckId}`,
    deckResetProgress: (deckId: string) => `${base}/api/decks/${deckId}/reset-progress`,

    cards: (deckId: string) => `${base}/api/decks/${deckId}/cards`,
    card: (deckId: string, cardId: string) => `${base}/api/decks/${deckId}/cards/${cardId}`,

    studySessions: `${base}/api/study-sessions`,
    studySession: (sessionId: string) => `${base}/api/study-sessions/${sessionId}`,
    studySessionGrades: (sessionId: string) => `${base}/api/study-sessions/${sessionId}/grades`,
    studySessionComplete: (sessionId: string) => `${base}/api/study-sessions/${sessionId}/complete`,
  };
}

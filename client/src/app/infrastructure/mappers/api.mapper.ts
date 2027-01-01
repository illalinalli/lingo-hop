import {
  Conversation,
  ConversationParticipant,
  ConversationSummary,
  TranscriptSegment,
} from '../../domain/models/conversation.model';
import { Card, DeckDetails, Deck } from '../../domain/models/deck.model';
import {
  Friend,
  FriendRequest,
  FriendsOverview,
  UserSearchResult,
  UserSummary,
} from '../../domain/models/friend.model';
import { LearnerProfile } from '../../domain/models/learner.model';
import {
  StudyCard,
  StudySession,
  StudySessionState,
} from '../../domain/models/study-session.model';
import {
  TutorCorrection,
  TutorSession,
  TutorSessionSummary,
  TutorTurn,
} from '../../domain/models/tutor.model';
import {
  CardDto,
  ConversationDto,
  ConversationParticipantDto,
  ConversationSummaryDto,
  DeckDetailsDto,
  DeckDto,
  FriendDto,
  FriendRequestDto,
  FriendsOverviewDto,
  LearnerProfileDto,
  StudyCardDto,
  StudySessionDto,
  StudySessionStateDto,
  TranscriptSegmentDto,
  TutorCorrectionDto,
  TutorSessionDto,
  TutorSessionSummaryDto,
  TutorTurnDto,
  UserSearchResultDto,
  UserSummaryDto,
} from '../dto/api.dto';

/** Turns wire DTOs into domain models: nullables become optionals, ISO strings become Dates. */

const optional = (value: string | null | undefined): string | undefined =>
  value === null || value === undefined || value === '' ? undefined : value;

const date = (value: string): Date => new Date(value);

const optionalDate = (value: string | null | undefined): Date | undefined =>
  value ? new Date(value) : undefined;

export function toLearnerProfile(dto: LearnerProfileDto): LearnerProfile {
  return {
    id: dto.id,
    telegramId: dto.telegramId,
    displayName: dto.displayName,
    firstName: dto.firstName,
    lastName: optional(dto.lastName),
    username: optional(dto.username),
    languageCode: optional(dto.languageCode),
    level: dto.level,
    experience: dto.experience,
    experienceIntoLevel: dto.experienceIntoLevel,
    experiencePerLevel: dto.experiencePerLevel,
    levelProgress: dto.levelProgress,
    streak: dto.streak,
    longestStreak: dto.longestStreak,
    dailyGoalCards: dto.dailyGoalCards,
    cardsReviewedToday: dto.cardsReviewedToday,
    dailyGoalCompleted: dto.dailyGoalCompleted,
    pendingExperience: dto.pendingExperience,
    deckCount: dto.deckCount,
    createdAtUtc: date(dto.createdAtUtc),
  };
}

export function toCard(dto: CardDto): Card {
  return {
    id: dto.id,
    term: dto.term,
    translation: dto.translation,
    partOfSpeech: dto.partOfSpeech,
    example: optional(dto.example),
    timesSeen: dto.timesSeen,
    timesKnown: dto.timesKnown,
    correctStreak: dto.correctStreak,
    isLearned: dto.isLearned,
    accuracy: dto.accuracy,
    lastReviewedAtUtc: optionalDate(dto.lastReviewedAtUtc),
    createdAtUtc: date(dto.createdAtUtc),
  };
}

export function toDeck(dto: DeckDto): Deck {
  return {
    id: dto.id,
    title: dto.title,
    icon: dto.icon,
    cardCount: dto.cardCount,
    learnedCardCount: dto.learnedCardCount,
    knownCardCount: dto.knownCardCount,
    completion: dto.completion,
    createdAtUtc: date(dto.createdAtUtc),
  };
}

export function toDeckDetails(dto: DeckDetailsDto): DeckDetails {
  return { ...toDeck(dto), cards: (dto.cards ?? []).map(toCard) };
}

export function toStudyCard(dto: StudyCardDto): StudyCard {
  return {
    cardId: dto.cardId,
    position: dto.position,
    term: dto.term,
    translation: dto.translation,
    partOfSpeech: dto.partOfSpeech,
    example: optional(dto.example),
    known: dto.known ?? null,
  };
}

export function toStudySession(dto: StudySessionDto): StudySession {
  return {
    id: dto.id,
    deckId: dto.deckId,
    deckTitle: dto.deckTitle,
    deckIcon: dto.deckIcon,
    status: dto.status,
    totalCards: dto.totalCards,
    answeredCards: dto.answeredCards,
    knownCards: dto.knownCards,
    unknownCards: dto.unknownCards,
    progress: dto.progress,
    currentCardId: optional(dto.currentCardId),
    experienceEarned: dto.experienceEarned,
    startedAtUtc: date(dto.startedAtUtc),
    completedAtUtc: optionalDate(dto.completedAtUtc),
    cards: (dto.cards ?? []).map(toStudyCard),
  };
}

export function toUserSummary(dto: UserSummaryDto): UserSummary {
  return {
    id: dto.id,
    displayName: dto.displayName,
    firstName: dto.firstName,
    lastName: optional(dto.lastName),
    username: optional(dto.username),
  };
}

export function toUserSearchResult(dto: UserSearchResultDto): UserSearchResult {
  return {
    user: toUserSummary(dto.user),
    relation: dto.relation,
    friendshipId: optional(dto.friendshipId),
  };
}

export function toFriend(dto: FriendDto): Friend {
  return {
    friendshipId: dto.friendshipId,
    user: toUserSummary(dto.user),
    createdAtUtc: date(dto.createdAtUtc),
  };
}

export function toFriendRequest(dto: FriendRequestDto): FriendRequest {
  return { id: dto.id, user: toUserSummary(dto.user), createdAtUtc: date(dto.createdAtUtc) };
}

export function toFriendsOverview(dto: FriendsOverviewDto): FriendsOverview {
  return {
    friends: (dto.friends ?? []).map(toFriend),
    incomingRequests: (dto.incomingRequests ?? []).map(toFriendRequest),
    outgoingRequests: (dto.outgoingRequests ?? []).map(toFriendRequest),
  };
}

export function toStudySessionState(dto: StudySessionStateDto): StudySessionState {
  return {
    session: toStudySession(dto.session),
    learner: toLearnerProfile(dto.learner),
  };
}

export function toConversationParticipant(dto: ConversationParticipantDto): ConversationParticipant {
  return {
    user: toUserSummary(dto.user),
    isOwner: dto.isOwner,
    speakerLabel: optional(dto.speakerLabel),
    joinedAtUtc: date(dto.joinedAtUtc),
  };
}

export function toTranscriptSegment(dto: TranscriptSegmentDto): TranscriptSegment {
  return {
    id: dto.id,
    speakerLabel: dto.speakerLabel,
    text: dto.text,
    startMs: dto.startMs,
    endMs: dto.endMs,
  };
}

export function toConversationSummary(dto: ConversationSummaryDto): ConversationSummary {
  return {
    id: dto.id,
    ownerUserId: dto.ownerUserId,
    status: dto.status,
    createdAtUtc: date(dto.createdAtUtc),
    participants: (dto.participants ?? []).map(toConversationParticipant),
  };
}

export function toConversation(dto: ConversationDto): Conversation {
  return {
    ...toConversationSummary(dto),
    segments: (dto.segments ?? []).map(toTranscriptSegment),
  };
}

export function toTutorCorrection(dto: TutorCorrectionDto): TutorCorrection {
  return {
    original: dto.original,
    corrected: dto.corrected,
    explanation: dto.explanation,
    explanationRussian: optional(dto.explanationRussian),
  };
}

export function toTutorTurn(dto: TutorTurnDto): TutorTurn {
  return {
    id: dto.id,
    speaker: dto.speaker,
    text: dto.text,
    wasInterrupted: dto.wasInterrupted,
    corrections: (dto.corrections ?? []).map(toTutorCorrection),
  };
}

export function toTutorSessionSummary(dto: TutorSessionSummaryDto): TutorSessionSummary {
  return { id: dto.id, topic: dto.topic, lastTurnAtUtc: date(dto.lastTurnAtUtc) };
}

export function toTutorSession(dto: TutorSessionDto): TutorSession {
  return { ...toTutorSessionSummary(dto), turns: (dto.turns ?? []).map(toTutorTurn) };
}

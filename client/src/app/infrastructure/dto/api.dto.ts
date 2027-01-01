import { ConversationStatus } from '../../domain/models/conversation.model';
import { PartOfSpeech } from '../../domain/models/deck.model';
import { FriendRelation } from '../../domain/models/friend.model';
import { StudySessionStatus } from '../../domain/models/study-session.model';
import { TutorTopic } from '../../domain/models/tutor.model';

/**
 * Wire shapes exactly as the API sends them - dates are ISO strings here and become
 * `Date` objects in the mappers. Keeping DTOs separate from domain models means a change
 * to the API contract is absorbed in one layer.
 */

export interface LearnerProfileDto {
  id: string;
  telegramId: number;
  displayName: string;
  firstName: string;
  lastName?: string | null;
  username?: string | null;
  languageCode?: string | null;
  level: number;
  experience: number;
  experienceIntoLevel: number;
  experiencePerLevel: number;
  levelProgress: number;
  streak: number;
  longestStreak: number;
  dailyGoalCards: number;
  cardsReviewedToday: number;
  dailyGoalCompleted: boolean;
  pendingExperience: number;
  deckCount: number;
  createdAtUtc: string;
}

export interface CardDto {
  id: string;
  term: string;
  translation: string;
  partOfSpeech: PartOfSpeech;
  example?: string | null;
  timesSeen: number;
  timesKnown: number;
  correctStreak: number;
  isLearned: boolean;
  accuracy: number;
  lastReviewedAtUtc?: string | null;
  createdAtUtc: string;
}

export interface DeckDto {
  id: string;
  title: string;
  icon: string;
  cardCount: number;
  learnedCardCount: number;
  knownCardCount: number;
  completion: number;
  createdAtUtc: string;
}

export interface DeckDetailsDto extends DeckDto {
  cards: CardDto[];
}

export interface StudyCardDto {
  cardId: string;
  position: number;
  term: string;
  translation: string;
  partOfSpeech: PartOfSpeech;
  example?: string | null;
  known?: boolean | null;
}

export interface StudySessionDto {
  id: string;
  deckId: string;
  deckTitle: string;
  deckIcon: string;
  status: StudySessionStatus;
  totalCards: number;
  answeredCards: number;
  knownCards: number;
  unknownCards: number;
  progress: number;
  currentCardId?: string | null;
  experienceEarned: number;
  startedAtUtc: string;
  completedAtUtc?: string | null;
  cards: StudyCardDto[];
}

export interface StudySessionStateDto {
  session: StudySessionDto;
  learner: LearnerProfileDto;
}

/** Request bodies. */

export interface CardDraftDto {
  term: string;
  translation: string;
  partOfSpeech?: string | null;
  example?: string | null;
}

export interface CreateDeckDto {
  title: string;
  icon?: string | null;
  cards?: CardDraftDto[] | null;
}

export interface UpdateDeckDto {
  title: string;
  icon?: string | null;
}

export interface StartStudySessionDto {
  deckId: string;
  cardLimit?: number | null;
}

export interface GradeCardDto {
  cardId: string;
  known: boolean;
}

export interface UpdateDailyGoalDto {
  cardsPerDay: number;
}

export interface SendFriendRequestDto {
  userId: string;
}

/** Friends. */

export interface UserSummaryDto {
  id: string;
  displayName: string;
  firstName: string;
  lastName?: string | null;
  username?: string | null;
}

export interface UserSearchResultDto {
  user: UserSummaryDto;
  relation: FriendRelation;
  friendshipId?: string | null;
}

export interface FriendDto {
  friendshipId: string;
  user: UserSummaryDto;
  createdAtUtc: string;
}

export interface FriendRequestDto {
  id: string;
  user: UserSummaryDto;
  createdAtUtc: string;
}

export interface FriendsOverviewDto {
  friends: FriendDto[];
  incomingRequests: FriendRequestDto[];
  outgoingRequests: FriendRequestDto[];
}

export interface FriendInviteDto {
  url: string;
  startParam: string;
}

/** Conversations. */

export interface ConversationParticipantDto {
  user: UserSummaryDto;
  isOwner: boolean;
  speakerLabel?: string | null;
  joinedAtUtc: string;
}

export interface TranscriptSegmentDto {
  id: string;
  speakerLabel: string;
  text: string;
  startMs: number;
  endMs: number;
}

export interface ConversationSummaryDto {
  id: string;
  ownerUserId: string;
  status: ConversationStatus;
  createdAtUtc: string;
  participants: ConversationParticipantDto[];
}

export interface ConversationDto extends ConversationSummaryDto {
  segments: TranscriptSegmentDto[];
}

export interface CreateConversationDto {
  participantIds: string[];
}

/** `Interim` from the live-conversation hub. */
export interface LiveInterimDto {
  speaker: number;
  speakerLabel: string;
  text: string;
}

/** `Final` from the live-conversation hub: an utterance already saved to the transcript. */
export interface LiveUtteranceDto {
  id: string;
  speaker: number;
  speakerLabel: string;
  text: string;
  startMs: number;
  endMs: number;
}

/** Tutor. */

export interface TutorStatusDto {
  isAvailable: boolean;
  hasTestParts: boolean;
  dailyLimitSeconds: number;
  remainingTodaySeconds: number;
  topics: TutorTopic[];
}

export interface TutorSessionSummaryDto {
  id: string;
  topic: TutorTopic;
  createdAtUtc: string;
  lastTurnAtUtc: string;
}

export interface TutorSessionDto extends TutorSessionSummaryDto {
  turns: TutorTurnDto[];
}

export interface TutorTurnDto {
  id: string;
  speaker: 'Learner' | 'Tutor';
  text: string;
  wasInterrupted: boolean;
  saidAtUtc: string;
  corrections: TutorCorrectionDto[];
}

export interface TutorCorrectionDto {
  original: string;
  corrected: string;
  explanation: string;
  explanationRussian?: string | null;
}

/** One item of the stream to the tutor hub: microphone audio, or how far an answer was played. */
export type TutorTalkMessageDto =
  { audio: string } | { reply: number; playedMs: number; isOver: boolean };

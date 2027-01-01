import { CardDto, StudyCardDto } from '../dto/api.dto';
import { toCard, toConversation, toFriendsOverview, toStudyCard } from './api.mapper';

const card: CardDto = {
  id: 'card-1',
  term: 'ticket',
  translation: 'билет',
  partOfSpeech: 'Noun',
  example: null,
  timesSeen: 4,
  timesKnown: 3,
  correctStreak: 0,
  isLearned: false,
  accuracy: 0.75,
  lastReviewedAtUtc: null,
  createdAtUtc: '2027-01-01T12:00:00Z',
};

const user = {
  id: 'user-1',
  displayName: 'Alina',
  firstName: 'Alina',
  lastName: null,
  username: '',
};

describe('api mapper', () => {
  it('turns nulls into undefined and ISO strings into dates', () => {
    const mapped = toCard(card);

    expect(mapped.example).toBeUndefined();
    expect(mapped.lastReviewedAtUtc).toBeUndefined();
    expect(mapped.createdAtUtc).toEqual(new Date(Date.UTC(2027, 0, 1, 12)));
  });

  it('keeps the review date when there is one', () => {
    const mapped = toCard({ ...card, lastReviewedAtUtc: '2027-01-02T00:00:00Z' });

    expect(mapped.lastReviewedAtUtc).toEqual(new Date(Date.UTC(2027, 0, 2)));
  });

  it.each([true, false, null])('keeps the answer %s of a lesson card', (known) => {
    const dto: StudyCardDto = {
      cardId: 'card-1',
      position: 0,
      term: 'ticket',
      translation: 'билет',
      partOfSpeech: 'Noun',
      example: 'One ticket, please.',
      known,
    };

    expect(toStudyCard(dto).known).toBe(known);
  });

  it('maps a conversation with its participants and transcript', () => {
    const conversation = toConversation({
      id: 'session-1',
      ownerUserId: 'user-1',
      status: 'Ready',
      createdAtUtc: '2027-01-01T12:00:00Z',
      participants: [
        { user, isOwner: true, speakerLabel: null, joinedAtUtc: '2027-01-01T12:00:00Z' },
      ],
      segments: [{ id: 's', speakerLabel: 'Speaker 1', text: 'Hello', startMs: 0, endMs: 500 }],
    });

    expect(conversation.participants[0].speakerLabel).toBeUndefined();
    expect(conversation.participants[0].user.username).toBeUndefined();
    expect(conversation.segments.map((line) => line.text)).toEqual(['Hello']);
  });

  it('maps an empty friends overview', () => {
    expect(toFriendsOverview({ friends: [], incomingRequests: [], outgoingRequests: [] })).toEqual({
      friends: [],
      incomingRequests: [],
      outgoingRequests: [],
    });
  });
});

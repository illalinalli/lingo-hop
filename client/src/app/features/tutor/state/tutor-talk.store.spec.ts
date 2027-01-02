import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { TutorRepository } from '../../../domain/ports/tutor.repository';
import {
  TutorPlayback,
  TutorTalkError,
  TutorTalkGateway,
  TutorTalkHandlers,
} from '../../../domain/ports/tutor-talk.gateway';
import { TalkDevices } from './talk-devices';
import { TutorTalkStore } from './tutor-talk.store';

/** What the fake phone has played, and whether it was told to fall silent. */
const phone = { playedMs: 0, isDone: false, stops: 0, pieces: 0 };

let speakInto: (chunk: Uint8Array) => void;

const devices: TalkDevices = {
  areSupported: true,
  microphone: () => ({
    start: (onChunk) => {
      speakInto = onChunk;
      return Promise.resolve();
    },
    stop: () => undefined,
  }),
  player: () => ({
    get playedMs() {
      return phone.playedMs;
    },
    get isDone() {
      return phone.isDone;
    },
    begin: () => Object.assign(phone, { playedMs: 0, isDone: false }),
    play: () => phone.pieces++,
    end: () => undefined,
    stop: () => {
      phone.stops++;
      return phone.playedMs;
    },
    close: () => undefined,
  }),
};

describe('TutorTalkStore', () => {
  let handlers: TutorTalkHandlers;
  let sent: TutorPlayback[];
  let audio: Uint8Array[];
  let breakOff: (error: Error) => void;
  let store: TutorTalkStore;
  const second = new Uint8Array(48_000);

  beforeEach(async () => {
    vi.useFakeTimers();
    Object.assign(phone, { playedMs: 0, isDone: false, stops: 0, pieces: 0 });
    sent = [];
    audio = [];
    const session = { id: 's1', topic: 'Food', lastTurnAtUtc: new Date(), turns: [] };
    TestBed.configureTestingModule({
      providers: [
        TutorTalkStore,
        { provide: TalkDevices, useValue: devices },
        {
          provide: TutorRepository,
          useValue: { get: () => of(session), status: () => of({ hasTestParts: true }) },
        },
        {
          provide: TutorTalkGateway,
          useValue: {
            open: (_: string, given: TutorTalkHandlers) => {
              handlers = given;
              return Promise.resolve({
                result: new Promise<void>((_, reject) => (breakOff = reject)),
                sendAudio: (chunk: Uint8Array) => audio.push(chunk),
                sendPlayback: (playback: TutorPlayback) => sent.push(playback),
                finish: () => Promise.resolve(),
                abort: () => undefined,
              });
            },
          },
        },
      ],
    });
    store = TestBed.inject(TutorTalkStore);
    await store.load('s1');
    await store.start();
  });

  afterEach(() => vi.useRealTimers());

  function speak(reply: number): void {
    handlers.phase('Thinking', reply);
    handlers.sentence(reply, 'First sentence.');
    handlers.audio(reply, second);
    handlers.sentence(reply, 'Second sentence.');
    handlers.audio(reply, second);
    handlers.phase('Speaking', reply);
  }

  it('knows when the learner talks to test parts', () => {
    expect(store.hasTestParts()).toBe(true);
  });

  it('reports how far the answer was played and shows the sentence being said', () => {
    speak(1);
    phone.playedMs = 1200;
    vi.advanceTimersByTime(200);

    expect(sent).toEqual([{ reply: 1, playedMs: 1200, isOver: false }]);
    expect(store.speaking()).toBe('Second sentence.');
  });

  it('falls silent at once when the learner speaks, and tells what was heard', () => {
    speak(1);
    phone.playedMs = 700;
    handlers.interrupted(1);

    expect(phone.stops).toBe(1);
    expect(sent).toEqual([{ reply: 1, playedMs: 700, isOver: true }]);

    // Audio that was already on its way is not played.
    handlers.audio(1, second);
    expect(phone.pieces).toBe(2);
  });

  /** Whether the server hears the learner right now. */
  function isHeard(): boolean {
    speakInto(new Uint8Array([7, 7, 7, 7]));
    const chunk = audio.at(-1)!;
    expect(chunk.length).toBe(4);
    return chunk.some((byte) => byte !== 0);
  }

  it('does not listen to the tutor from the speaker', () => {
    expect(isHeard()).toBe(true);
    handlers.phase('Thinking', 1);
    expect(isHeard()).toBe(true);

    speak(1);
    expect(isHeard()).toBe(false);

    handlers.replyEnded(1);
    phone.isDone = true;
    vi.advanceTimersByTime(200);
    expect(isHeard()).toBe(false);
    vi.advanceTimersByTime(250);
    expect(isHeard()).toBe(true);
  });

  it('listens again soon after the button', () => {
    speak(1);
    store.interrupt();
    expect(isHeard()).toBe(false);
    vi.advanceTimersByTime(250);
    expect(isHeard()).toBe(true);
  });

  it('listens all the time with headphones', () => {
    store.useHeadphones(true);
    speak(1);
    expect(isHeard()).toBe(true);
  });

  it('can be interrupted with the button, once', () => {
    speak(1);
    phone.playedMs = 300;
    store.interrupt();
    store.interrupt();
    handlers.interrupted(1);

    expect(sent).toEqual([{ reply: 1, playedMs: 300, isOver: true }]);
    expect(store.phase()).toBe('Listening');
  });

  it('reports the end of an answer once', () => {
    speak(1);
    handlers.replyEnded(1);
    phone.playedMs = 2000;
    phone.isDone = true;
    vi.advanceTimersByTime(1000);

    expect(sent).toEqual([{ reply: 1, playedMs: 2000, isOver: true }]);
  });

  it('adds corrections to the turn they belong to', () => {
    const turn = { id: 't1', speaker: 'Learner', text: 'I goed', wasInterrupted: false } as const;
    handlers.turn({ ...turn, corrections: [] });
    handlers.corrections('t1', [{ original: 'I goed', corrected: 'I went', explanation: 'x' }]);

    expect(store.turns()[0].corrections[0].corrected).toBe('I went');
  });

  it('says why the server ended the conversation', async () => {
    breakOff(new TutorTalkError('You talked for 15 minutes today. Come back tomorrow!'));
    await vi.advanceTimersByTimeAsync(0);

    expect(store.state()).toBe('idle');
    expect(store.message()).toContain('15 minutes');
  });

  it('ends when the screen is locked or the app is left, and says so', async () => {
    const hidden = vi.spyOn(document, 'hidden', 'get').mockReturnValue(true);
    document.dispatchEvent(new Event('visibilitychange'));
    await vi.advanceTimersByTimeAsync(0);

    expect(store.state()).toBe('idle');
    expect(store.message()).toContain('left the app');
    hidden.mockRestore();
  });

  it('goes on when the app comes back to the front', () => {
    document.dispatchEvent(new Event('visibilitychange'));
    expect(store.state()).toBe('talking');
  });

  it('reports what was heard before it ends', async () => {
    speak(1);
    phone.playedMs = 500;
    await store.end();

    expect(sent).toEqual([{ reply: 1, playedMs: 500, isOver: true }]);
    expect(store.state()).toBe('idle');
  });
});

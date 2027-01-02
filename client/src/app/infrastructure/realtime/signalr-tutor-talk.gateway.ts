import { Injectable, inject } from '@angular/core';
import { HubConnection, HubConnectionBuilder, LogLevel, Subject } from '@microsoft/signalr';
import { TelegramService } from '../../core/telegram/telegram.service';
import { TutorPhase } from '../../domain/models/tutor.model';
import {
  TutorPlayback,
  TutorTalkConnection,
  TutorTalkError,
  TutorTalkGateway,
  TutorTalkHandlers,
} from '../../domain/ports/tutor-talk.gateway';
import { TutorCorrectionDto, TutorTalkMessageDto, TutorTurnDto } from '../dto/api.dto';
import { apiRoutes } from '../http/api-routes';
import { toTutorCorrection, toTutorTurn } from '../mappers/api.mapper';
import {
  CLOSE_REASON_WAIT_MS,
  delay,
  fromBase64,
  serverMessage,
  toBase64,
} from './signalr-helpers';

/** SignalR adapter for {@link TutorTalkGateway}: the API's tutor hub and its `Talk` method. */
@Injectable()
export class SignalRTutorTalkGateway extends TutorTalkGateway {
  private readonly telegram = inject(TelegramService);
  private readonly routes = apiRoutes();

  async open(sessionId: string, handlers: TutorTalkHandlers): Promise<TutorTalkConnection> {
    const connection = new HubConnectionBuilder()
      // As in the live-transcription gateway: the signed launch payload is the access token.
      .withUrl(this.routes.tutorHub, { accessTokenFactory: () => this.telegram.initData })
      .configureLogging(LogLevel.Warning)
      .build();

    connection.on('Phase', (phase: TutorPhase, reply: number) => handlers.phase(phase, reply));
    connection.on('Hearing', (text: string) => handlers.hearing(text));
    connection.on('Turn', (turn: TutorTurnDto) => handlers.turn(toTutorTurn(turn)));
    connection.on('Sentence', (reply: number, text: string) => handlers.sentence(reply, text));
    connection.on('Audio', (reply: number, audio: string) =>
      handlers.audio(reply, fromBase64(audio)),
    );
    connection.on('ReplyEnded', (reply: number) => handlers.replyEnded(reply));
    connection.on('Interrupted', (reply: number) => handlers.interrupted(reply));
    connection.on('Corrections', (turnId: string, corrections: TutorCorrectionDto[]) =>
      handlers.corrections(turnId, corrections.map(toTutorCorrection)),
    );
    connection.on('TimeLeft', (seconds: number) => handlers.timeLeft(seconds));
    connection.on('Notice', (message: string) => handlers.notice(message));

    let closeError: Error | undefined;
    const closed = new Promise<void>((resolve) =>
      connection.onclose((error) => {
        closeError = error;
        resolve();
      }),
    );

    try {
      await connection.start();
    } catch (error) {
      throw new TutorTalkError(serverMessage(error) ?? 'Could not connect to the tutor.');
    }

    const input = new Subject<TutorTalkMessageDto>();
    const result = (async () => {
      let reason: string | null;
      try {
        reason = await connection.invoke<string | null>('Talk', sessionId, input);
      } catch (error) {
        await Promise.race([closed, delay(CLOSE_REASON_WAIT_MS)]);
        throw new TutorTalkError(
          serverMessage(closeError) ?? serverMessage(error) ?? 'The connection was lost.',
        );
      }
      // The server's way to say why it ended the conversation, such as no time left.
      if (reason) {
        throw new TutorTalkError(reason);
      }
    })();
    // An aborted conversation is not asked how it ended; that is not an unhandled error.
    result.catch(() => undefined);

    return new SignalRTutorTalk(connection, input, result);
  }
}

class SignalRTutorTalk implements TutorTalkConnection {
  private finished = false;

  constructor(
    private readonly connection: HubConnection,
    private readonly input: Subject<TutorTalkMessageDto>,
    readonly result: Promise<void>,
  ) {}

  sendAudio(chunk: Uint8Array): void {
    this.send({ audio: toBase64(chunk) });
  }

  sendPlayback(playback: TutorPlayback): void {
    this.send({ ...playback });
  }

  async finish(timeoutMs: number): Promise<void> {
    if (!this.finished) {
      this.finished = true;
      this.input.complete();
    }

    try {
      await Promise.race([
        this.result,
        delay(timeoutMs).then(() => {
          throw new TutorTalkError('Saving the last words took too long.');
        }),
      ]);
    } finally {
      await this.connection.stop();
    }
  }

  abort(): void {
    this.finished = true;
    void this.connection.stop();
  }

  private send(message: TutorTalkMessageDto): void {
    if (!this.finished) {
      this.input.next(message);
    }
  }
}

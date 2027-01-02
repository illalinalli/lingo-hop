import { Injectable, inject } from '@angular/core';
import { HubConnection, HubConnectionBuilder, LogLevel, Subject } from '@microsoft/signalr';
import { TelegramService } from '../../core/telegram/telegram.service';
import {
  LiveTranscriptionError,
  LiveTranscriptionGateway,
  LiveTranscriptionHandlers,
  LiveTranscriptionSession,
} from '../../domain/ports/live-transcription.gateway';
import { LiveInterimDto, LiveUtteranceDto } from '../dto/api.dto';
import { apiRoutes } from '../http/api-routes';
import { CLOSE_REASON_WAIT_MS, delay, serverMessage, toBase64 } from './signalr-helpers';

/**
 * SignalR adapter for {@link LiveTranscriptionGateway}: connects to the API's live-conversation
 * hub and streams the audio to its `Transcribe` method as base64 chunks.
 */
@Injectable()
export class SignalRLiveTranscriptionGateway extends LiveTranscriptionGateway {
  private readonly telegram = inject(TelegramService);
  private readonly routes = apiRoutes();

  async open(
    sessionId: string,
    handlers: LiveTranscriptionHandlers,
  ): Promise<LiveTranscriptionSession> {
    const connection = new HubConnectionBuilder()
      .withUrl(this.routes.liveConversationHub(sessionId), {
        // Browsers open WebSockets without custom headers, so the signed launch payload goes
        // as SignalR's access token: a header where possible, `access_token` in the query on
        // WebSockets. Outside Telegram it is empty and the API's development fallback applies.
        accessTokenFactory: () => this.telegram.initData,
      })
      .configureLogging(LogLevel.Warning)
      .build();

    connection.on('Interim', (dto: LiveInterimDto) =>
      handlers.interim({ speaker: dto.speaker, speakerLabel: dto.speakerLabel, text: dto.text }),
    );
    connection.on('Final', (dto: LiveUtteranceDto) =>
      handlers.final({
        id: dto.id,
        speaker: dto.speaker,
        speakerLabel: dto.speakerLabel,
        text: dto.text,
        startMs: dto.startMs,
        endMs: dto.endMs,
      }),
    );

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
      throw new LiveTranscriptionError(
        serverMessage(error) ?? 'Could not connect for live transcription.',
      );
    }

    const audio = new Subject<string>();
    const result = (async () => {
      try {
        await connection.invoke('Transcribe', audio);
      } catch (error) {
        // A refusal on connect (not a participant, say) closes the connection, and its close
        // message carries the reason; the failed call only says it was cancelled.
        await Promise.race([closed, delay(CLOSE_REASON_WAIT_MS)]);
        throw new LiveTranscriptionError(
          serverMessage(closeError) ?? serverMessage(error) ?? 'The connection was lost.',
        );
      }
    })();
    // A session that is aborted is not asked how it ended; that is not an unhandled error.
    result.catch(() => undefined);

    return new SignalRLiveSession(connection, audio, result);
  }
}

class SignalRLiveSession implements LiveTranscriptionSession {
  private finished = false;

  constructor(
    private readonly connection: HubConnection,
    private readonly audio: Subject<string>,
    readonly result: Promise<void>,
  ) {}

  send(chunk: Uint8Array): void {
    if (!this.finished) {
      this.audio.next(toBase64(chunk));
    }
  }

  async finish(timeoutMs: number): Promise<void> {
    if (!this.finished) {
      this.finished = true;
      this.audio.complete();
    }

    try {
      await Promise.race([
        this.result,
        delay(timeoutMs).then(() => {
          throw new LiveTranscriptionError('Saving the last words took too long.');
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
}

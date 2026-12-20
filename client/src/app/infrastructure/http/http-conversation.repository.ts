import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { Conversation, ConversationSummary } from '../../domain/models/conversation.model';
import { ConversationRepository } from '../../domain/ports/conversation.repository';
import { ConversationDto, ConversationSummaryDto, CreateConversationDto } from '../dto/api.dto';
import { toConversation, toConversationSummary } from '../mappers/api.mapper';
import { apiRoutes } from './api-routes';

/** HTTP adapter for {@link ConversationRepository}. */
@Injectable()
export class HttpConversationRepository extends ConversationRepository {
  private readonly http = inject(HttpClient);
  private readonly routes = apiRoutes();

  list(): Observable<readonly ConversationSummary[]> {
    return this.http
      .get<ConversationSummaryDto[]>(this.routes.conversations)
      .pipe(map((sessions) => sessions.map(toConversationSummary)));
  }

  get(sessionId: string): Observable<Conversation> {
    return this.http.get<ConversationDto>(this.routes.conversation(sessionId)).pipe(map(toConversation));
  }

  create(participantIds: readonly string[]): Observable<Conversation> {
    const body: CreateConversationDto = { participantIds: [...participantIds] };
    return this.http.post<ConversationDto>(this.routes.conversations, body).pipe(map(toConversation));
  }

  uploadAudio(sessionId: string, recording: Blob): Observable<Conversation> {
    // The recording is the body itself, not a form: the API streams it on to transcription.
    return this.http
      .post<ConversationDto>(this.routes.conversationAudio(sessionId), recording, {
        headers: { 'Content-Type': recording.type || 'audio/webm' },
      })
      .pipe(map(toConversation));
  }
}

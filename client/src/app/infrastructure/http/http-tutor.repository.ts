import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import {
  TutorSession,
  TutorSessionSummary,
  TutorStatus,
  TutorTopic,
} from '../../domain/models/tutor.model';
import { TutorRepository } from '../../domain/ports/tutor.repository';
import { TutorSessionDto, TutorSessionSummaryDto, TutorStatusDto } from '../dto/api.dto';
import { toTutorSession, toTutorSessionSummary } from '../mappers/api.mapper';
import { apiRoutes } from './api-routes';

/** HTTP adapter for {@link TutorRepository}. */
@Injectable()
export class HttpTutorRepository extends TutorRepository {
  private readonly http = inject(HttpClient);
  private readonly routes = apiRoutes();

  status(): Observable<TutorStatus> {
    return this.http.get<TutorStatusDto>(this.routes.tutor);
  }

  list(): Observable<readonly TutorSessionSummary[]> {
    return this.http
      .get<TutorSessionSummaryDto[]>(this.routes.tutorSessions)
      .pipe(map((sessions) => sessions.map(toTutorSessionSummary)));
  }

  get(sessionId: string): Observable<TutorSession> {
    return this.http
      .get<TutorSessionDto>(this.routes.tutorSession(sessionId))
      .pipe(map(toTutorSession));
  }

  start(topic: TutorTopic): Observable<TutorSession> {
    return this.http
      .post<TutorSessionDto>(this.routes.tutorSessions, { topic })
      .pipe(map(toTutorSession));
  }
}

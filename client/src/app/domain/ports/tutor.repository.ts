import { Observable } from 'rxjs';
import { TutorSession, TutorSessionSummary, TutorStatus, TutorTopic } from '../models/tutor.model';

/** Port for the tutor's conversations as they are kept: text, without the audio. */
export abstract class TutorRepository {
  abstract status(): Observable<TutorStatus>;
  abstract list(): Observable<readonly TutorSessionSummary[]>;
  abstract get(sessionId: string): Observable<TutorSession>;
  abstract start(topic: TutorTopic): Observable<TutorSession>;
}

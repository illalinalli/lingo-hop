import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { TutorSession, TutorTopic } from '../../domain/models/tutor.model';
import { TutorRepository } from '../../domain/ports/tutor.repository';

/** Creates a conversation with the tutor on a topic. */
@Injectable({ providedIn: 'root' })
export class StartTutorSessionUseCase {
  private readonly tutor = inject(TutorRepository);

  execute(topic: TutorTopic): Promise<TutorSession> {
    return firstValueFrom(this.tutor.start(topic));
  }
}

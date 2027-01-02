import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { TutorSession } from '../../domain/models/tutor.model';
import { TutorRepository } from '../../domain/ports/tutor.repository';

/** One conversation with everything that was said. */
@Injectable({ providedIn: 'root' })
export class GetTutorSessionUseCase {
  private readonly tutor = inject(TutorRepository);

  execute(sessionId: string): Promise<TutorSession> {
    return firstValueFrom(this.tutor.get(sessionId));
  }
}

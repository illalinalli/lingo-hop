import { Injectable, inject } from '@angular/core';
import { firstValueFrom, forkJoin } from 'rxjs';
import { TutorSessionSummary, TutorStatus } from '../../domain/models/tutor.model';
import { TutorRepository } from '../../domain/ports/tutor.repository';

export interface TutorOverview {
  readonly status: TutorStatus;
  readonly sessions: readonly TutorSessionSummary[];
}

/** Today's talking time and the learner's earlier conversations. */
@Injectable({ providedIn: 'root' })
export class LoadTutorOverviewUseCase {
  private readonly tutor = inject(TutorRepository);

  execute(): Promise<TutorOverview> {
    return firstValueFrom(forkJoin({ status: this.tutor.status(), sessions: this.tutor.list() }));
  }

  /** Only whether the tutor can be talked to, for the way in from elsewhere. */
  async isAvailable(): Promise<boolean> {
    return (await firstValueFrom(this.tutor.status())).isAvailable;
  }

  /** Whether the learner talks to test parts and not to the real tutor. */
  async hasTestParts(): Promise<boolean> {
    return (await firstValueFrom(this.tutor.status())).hasTestParts;
  }
}

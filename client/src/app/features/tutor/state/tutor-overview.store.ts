import { Injectable, inject, signal } from '@angular/core';
import {
  LoadTutorOverviewUseCase,
  TutorOverview,
} from '../../../application/tutor/load-tutor-overview.use-case';
import { StartTutorSessionUseCase } from '../../../application/tutor/start-tutor-session.use-case';
import { TutorTopic } from '../../../domain/models/tutor.model';

/** State for choosing what to talk about. */
@Injectable()
export class TutorOverviewStore {
  private readonly loadOverview = inject(LoadTutorOverviewUseCase);
  private readonly startSession = inject(StartTutorSessionUseCase);

  private readonly overviewState = signal<TutorOverview | null>(null);
  private readonly loadingState = signal(true);
  private readonly startingState = signal(false);

  readonly overview = this.overviewState.asReadonly();
  readonly isLoading = this.loadingState.asReadonly();
  readonly isStarting = this.startingState.asReadonly();

  async load(): Promise<void> {
    this.loadingState.set(true);
    try {
      this.overviewState.set(await this.loadOverview.execute());
    } catch {
      // Already surfaced by the HTTP error interceptor.
      this.overviewState.set(null);
    } finally {
      this.loadingState.set(false);
    }
  }

  /** @returns the new conversation's id, or null when it could not be created. */
  async start(topic: TutorTopic): Promise<string | null> {
    this.startingState.set(true);
    try {
      return (await this.startSession.execute(topic)).id;
    } catch {
      return null;
    } finally {
      this.startingState.set(false);
    }
  }
}

import { LoadLearnerProfileUseCase } from '../../application/learner/load-learner-profile.use-case';
import { LearnerStore } from '../../core/state/learner.store';
import { ConversationStatus } from '../../domain/models/conversation.model';

/** What each status reads as in the UI. */
export const STATUS_LABELS: Readonly<Record<ConversationStatus, string>> = {
  Open: 'Not recorded yet',
  Processing: 'Transcribing…',
  Live: 'Live now',
  Ready: 'Transcript ready',
  Failed: 'Transcription failed',
};

/**
 * These pages tell "you" apart from the other participants, which needs the learner's id.
 * Opened straight from a link, nothing has loaded the learner yet.
 */
export function loadLearnerIfNeeded(learner: LearnerStore, loadProfile: LoadLearnerProfileUseCase): void {
  if (!learner.isLoaded()) {
    loadProfile.execute().catch(() => {
      // Reported by the HTTP error interceptor.
    });
  }
}

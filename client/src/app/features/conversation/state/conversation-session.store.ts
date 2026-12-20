import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { GetConversationUseCase } from '../../../application/conversations/get-conversation.use-case';
import {
  RecordingTooLargeError,
  UploadConversationAudioUseCase,
} from '../../../application/conversations/upload-conversation-audio.use-case';
import { ToastService } from '../../../core/notifications/toast.service';
import {
  Conversation,
  canAcceptRecording,
  canGoLive,
  groupBySpeaker,
  speakersOf,
} from '../../../domain/models/conversation.model';

/** While someone else's recording is being transcribed, look again this often. */
const PROCESSING_POLL_MS = 5000;

export type UploadOutcome = 'ready' | 'failed' | 'error';

/** State for one conversation: participants, upload progress and the transcript. */
@Injectable()
export class ConversationSessionStore {
  private readonly getConversation = inject(GetConversationUseCase);
  private readonly uploadAudio = inject(UploadConversationAudioUseCase);
  private readonly toasts = inject(ToastService);

  private readonly conversationState = signal<Conversation | null>(null);
  private readonly loadingState = signal(true);
  private readonly uploadingState = signal(false);

  private sessionId: string | undefined;
  private pollTimer: ReturnType<typeof setTimeout> | undefined;
  /** This page is streaming live itself, so there is nothing to poll for. */
  private streamingLive = false;

  readonly conversation = this.conversationState.asReadonly();
  readonly isLoading = this.loadingState.asReadonly();
  readonly isUploading = this.uploadingState.asReadonly();

  readonly status = computed(() => this.conversationState()?.status);
  readonly participants = computed(() => this.conversationState()?.participants ?? []);
  readonly canRecord = computed(() => {
    const status = this.status();
    return !!status && canAcceptRecording(status) && !this.uploadingState();
  });
  readonly canGoLive = computed(() => {
    const status = this.status();
    return !!status && canGoLive(status) && !this.uploadingState();
  });
  readonly turns = computed(() => groupBySpeaker(this.conversationState()?.segments ?? []));
  readonly speakers = computed(() => speakersOf(this.conversationState()?.segments ?? []));

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.pollTimer));
  }

  async load(sessionId: string): Promise<void> {
    this.sessionId = sessionId;
    clearTimeout(this.pollTimer);
    this.loadingState.set(true);
    try {
      this.apply(await this.getConversation.execute(sessionId));
    } catch {
      // Reported by the HTTP error interceptor; the page shows "not found".
      this.conversationState.set(null);
    } finally {
      this.loadingState.set(false);
    }
  }

  /** Sends the recording and waits for the transcript. */
  async upload(recording: Blob): Promise<UploadOutcome> {
    const sessionId = this.sessionId;
    if (!sessionId || this.uploadingState()) {
      return 'error';
    }

    this.uploadingState.set(true);
    try {
      const conversation = await this.uploadAudio.execute(sessionId, recording);
      this.apply(conversation);

      if (conversation.status === 'Ready') {
        this.toasts.success(
          conversation.segments.length > 0 ? 'Transcript ready' : 'No speech was recognised in the recording',
        );
        return 'ready';
      }

      this.toasts.error('Transcription failed. Try sending the recording again.');
      return 'failed';
    } catch (error) {
      if (error instanceof RecordingTooLargeError) {
        this.toasts.error('The recording is larger than 25 MB - record a shorter one.');
      }
      // HTTP failures are reported by the interceptor. A 409 means someone else is already
      // sending theirs, so pick up whatever state the session is in now (and poll if needed).
      this.uploadingState.set(false);
      await this.refresh();
      return 'error';
    } finally {
      this.uploadingState.set(false);
    }
  }

  /**
   * This page starts or stops streaming live. While it streams, the session is not polled;
   * afterwards it is read again, to show the saved transcript.
   */
  async setStreamingLive(streaming: boolean): Promise<void> {
    this.streamingLive = streaming;
    clearTimeout(this.pollTimer);
    if (!streaming) {
      await this.refresh();
    }
  }

  private async refresh(): Promise<void> {
    if (!this.sessionId) {
      return;
    }

    try {
      this.apply(await this.getConversation.execute(this.sessionId));
    } catch {
      // Reported by the HTTP error interceptor.
    }
  }

  private apply(conversation: Conversation): void {
    this.conversationState.set(conversation);

    // Another participant's upload or live stream is running: check back until it settles.
    clearTimeout(this.pollTimer);
    const othersAtWork = conversation.status === 'Processing' || conversation.status === 'Live';
    if (othersAtWork && !this.uploadingState() && !this.streamingLive) {
      this.pollTimer = setTimeout(() => void this.refresh(), PROCESSING_POLL_MS);
    }
  }
}

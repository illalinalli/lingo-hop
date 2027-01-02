import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter, withComponentInputBinding, withInMemoryScrolling } from '@angular/router';

import { routes } from './app.routes';
import { APP_CONFIG, readRuntimeConfig } from './core/config/app-config';
import { apiErrorInterceptor } from './core/http/api-error.interceptor';
import { telegramAuthInterceptor } from './core/http/telegram-auth.interceptor';
import { ConversationRepository } from './domain/ports/conversation.repository';
import { DeckRepository } from './domain/ports/deck.repository';
import { FriendRepository } from './domain/ports/friend.repository';
import { LearnerRepository } from './domain/ports/learner.repository';
import { LiveTranscriptionGateway } from './domain/ports/live-transcription.gateway';
import { StudyRepository } from './domain/ports/study.repository';
import { TutorTalkGateway } from './domain/ports/tutor-talk.gateway';
import { TutorRepository } from './domain/ports/tutor.repository';
import { HttpConversationRepository } from './infrastructure/http/http-conversation.repository';
import { HttpDeckRepository } from './infrastructure/http/http-deck.repository';
import { HttpFriendRepository } from './infrastructure/http/http-friend.repository';
import { HttpLearnerRepository } from './infrastructure/http/http-learner.repository';
import { HttpStudyRepository } from './infrastructure/http/http-study.repository';
import { HttpTutorRepository } from './infrastructure/http/http-tutor.repository';
import { SignalRLiveTranscriptionGateway } from './infrastructure/realtime/signalr-live-transcription.gateway';
import { SignalRTutorTalkGateway } from './infrastructure/realtime/signalr-tutor-talk.gateway';

/**
 * Composition root of the front end.
 *
 * This is the only place where the domain's ports are bound to concrete adapters, which is
 * what keeps `domain/` and `application/` free of any knowledge about HTTP.
 */
export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),

    provideRouter(
      routes,
      // Route params arrive as component inputs (deckId).
      withComponentInputBinding(),
      withInMemoryScrolling({ scrollPositionRestoration: 'top' }),
    ),

    provideHttpClient(
      withInterceptors([
        // Order matters: attach credentials first, then translate failures.
        telegramAuthInterceptor,
        apiErrorInterceptor,
      ]),
    ),

    { provide: APP_CONFIG, useFactory: readRuntimeConfig },

    // Ports -> adapters.
    { provide: LearnerRepository, useClass: HttpLearnerRepository },
    { provide: DeckRepository, useClass: HttpDeckRepository },
    { provide: StudyRepository, useClass: HttpStudyRepository },
    { provide: FriendRepository, useClass: HttpFriendRepository },
    { provide: ConversationRepository, useClass: HttpConversationRepository },
    { provide: LiveTranscriptionGateway, useClass: SignalRLiveTranscriptionGateway },
    { provide: TutorRepository, useClass: HttpTutorRepository },
    { provide: TutorTalkGateway, useClass: SignalRTutorTalkGateway },
  ],
};

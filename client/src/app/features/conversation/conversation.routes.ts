import { Routes } from '@angular/router';

/** Conversation practice, loaded only when the learner first opens the Talk tab. */
const CONVERSATION_ROUTES: Routes = [
  {
    path: '',
    title: 'Conversations · LingoHop',
    loadComponent: () => import('./conversation-list-page'),
  },
  {
    // Must precede ':sessionId'.
    path: 'new',
    title: 'New conversation · LingoHop',
    loadComponent: () => import('./conversation-create-page'),
  },
  {
    path: ':sessionId',
    title: 'Conversation · LingoHop',
    loadComponent: () => import('./conversation-session-page'),
  },
];

export default CONVERSATION_ROUTES;

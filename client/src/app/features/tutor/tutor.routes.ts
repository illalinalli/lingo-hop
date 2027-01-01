import { Routes } from '@angular/router';

/** Talking with the tutor, loaded only when the learner first opens it. */
const TUTOR_ROUTES: Routes = [
  {
    path: '',
    title: 'Tutor · LingoHop',
    loadComponent: () => import('./tutor-page'),
  },
  {
    path: ':sessionId',
    title: 'Talk · LingoHop',
    loadComponent: () => import('./tutor-talk-page'),
  },
];

export default TUTOR_ROUTES;

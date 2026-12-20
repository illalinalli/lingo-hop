import { Routes } from '@angular/router';

/** The friends feature, loaded only when the learner first opens the Friends tab. */
const FRIENDS_ROUTES: Routes = [
  {
    path: '',
    title: 'Friends · LingoHop',
    loadComponent: () => import('./friends-page'),
  },
];

export default FRIENDS_ROUTES;

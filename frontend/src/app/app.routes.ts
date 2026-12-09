import { Routes } from '@angular/router';
import { adminGuard, signedInGuard } from './auth/auth';
import { Invite } from './auth/invite';
import { Login } from './auth/login';
import { Welcome } from './auth/welcome';
import { Dashboard } from './dashboard/dashboard';
import { notBuilt } from './shared/not-built';
import { Shell } from './shell/shell';

// Each section of the navigation panel has a folder with its own routes, loaded when it is first opened.
export const routes: Routes = [
  { path: 'login', pathMatch: 'full', title: 'Welcome | Signal Rx', component: Welcome },
  { path: 'login/email', title: 'Log in | Signal Rx', component: Login },
  { path: 'invite', title: 'Create your account | Signal Rx', component: Invite },
  {
    path: 'app',
    component: Shell,
    canActivate: [signedInGuard],
    children: [
      { path: '', pathMatch: 'full', title: 'Dashboard | Signal Rx', component: Dashboard },
      notBuilt('datasets', 'Datasets'),
      {
        path: 'submissions',
        loadChildren: () => import('./submissions/submissions.routes'),
      },
      {
        path: 'organizations',
        canActivate: [adminGuard],
        loadChildren: () => import('./organizations/organizations.routes'),
      },
      {
        path: 'integrations',
        canActivate: [adminGuard],
        loadChildren: () => import('./integrations/integrations.routes'),
      },
      {
        path: 'elements',
        canActivate: [adminGuard],
        loadChildren: () => import('./elements/elements.routes'),
      },
      {
        path: 'structures',
        canActivate: [adminGuard],
        loadChildren: () => import('./structures/structures.routes'),
      },
    ],
  },
  { path: '**', redirectTo: 'app' },
];

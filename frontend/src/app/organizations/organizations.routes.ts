import { Routes } from '@angular/router';
import { notBuilt } from '../shared/not-built';
import { Users } from './users/users';

export default [
  notBuilt('reports', 'Reports'),
  notBuilt('settings', 'Settings'),
  { path: 'users', title: 'Users | Signal Rx', component: Users },
  notBuilt('user-activity-log', 'User activity log'),
  notBuilt('groups', 'Groups'),
] satisfies Routes;

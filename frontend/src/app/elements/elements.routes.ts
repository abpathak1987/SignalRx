import { Routes } from '@angular/router';
import { notBuilt } from '../shared/not-built';
import { Lists } from './lists/lists';

export default [
  notBuilt('field-sets', 'Field sets'),
  notBuilt('patterns', 'Patterns'),
  { path: 'lists', title: 'Lists | Signal Rx', component: Lists },
  notBuilt('powered-lists', 'Powered lists'),
] satisfies Routes;

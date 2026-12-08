import { Routes } from '@angular/router';
import { notBuilt } from '../shared/not-built';
import { poweredLists, standardLists } from './lists/list-kind';
import { listRoutes } from './lists/lists.routes';
import { patternRoutes } from './patterns/patterns.routes';

export default [
  notBuilt('field-sets', 'Field sets'),
  ...patternRoutes,
  listRoutes(standardLists),
  listRoutes(poweredLists),
] satisfies Routes;

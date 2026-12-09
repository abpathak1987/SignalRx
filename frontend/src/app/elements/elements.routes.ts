import { Routes } from '@angular/router';
import { fieldSetRoutes } from './field-sets/field-sets.routes';
import { poweredLists, standardLists } from './lists/list-kind';
import { listRoutes } from './lists/lists.routes';
import { patternRoutes } from './patterns/patterns.routes';

export default [
  ...fieldSetRoutes,
  ...patternRoutes,
  listRoutes(standardLists),
  listRoutes(poweredLists),
] satisfies Routes;

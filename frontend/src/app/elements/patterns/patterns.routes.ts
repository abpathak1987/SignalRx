import { Routes } from '@angular/router';
import { unsavedChangesGuard } from '../../shared/unsaved-changes';
import { PatternEditor } from './pattern-editor';
import { Patterns } from './patterns';

const canDeactivate = [unsavedChangesGuard];

export const patternRoutes: Routes = [
  { path: 'patterns', pathMatch: 'full', title: 'Patterns | Signal Rx', component: Patterns },
  {
    path: 'patterns/create',
    title: 'Create pattern | Signal Rx',
    component: PatternEditor,
    canDeactivate,
  },
  {
    path: 'patterns/:id',
    title: 'Edit pattern | Signal Rx',
    component: PatternEditor,
    canDeactivate,
  },
];

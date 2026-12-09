import { Routes } from '@angular/router';
import { unsavedChangesGuard } from '../../shared/unsaved-changes';
import { FieldSetEditor } from './field-set-editor';
import { FieldSets } from './field-sets';

const canDeactivate = [unsavedChangesGuard];

export const fieldSetRoutes: Routes = [
  { path: 'field-sets', pathMatch: 'full', title: 'Field sets | Signal Rx', component: FieldSets },
  {
    path: 'field-sets/create',
    title: 'Create a field set | Signal Rx',
    component: FieldSetEditor,
    canDeactivate,
  },
  {
    path: 'field-sets/:id',
    title: 'Edit field set | Signal Rx',
    component: FieldSetEditor,
    canDeactivate,
  },
];

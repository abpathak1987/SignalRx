import { Route } from '@angular/router';
import { unsavedChangesGuard } from '../../shared/unsaved-changes';
import { ListEditor } from './list-editor';
import { LIST_KIND, ListKind } from './list-kind';
import { Lists } from './lists';
import { ListsApi } from './lists-api';

/** The overview of a section's lists, and the page to create or edit one. */
export function listRoutes(kind: ListKind): Route {
  const canDeactivate = [unsavedChangesGuard];
  return {
    path: kind.path,
    providers: [{ provide: LIST_KIND, useValue: kind }, ListsApi],
    children: [
      { path: '', pathMatch: 'full', title: `${kind.heading} | Signal Rx`, component: Lists },
      {
        path: 'create',
        title: `Create a ${kind.noun} | Signal Rx`,
        component: ListEditor,
        canDeactivate,
      },
      { path: ':id', title: `Edit ${kind.noun} | Signal Rx`, component: ListEditor, canDeactivate },
    ],
  };
}

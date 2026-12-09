import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { LIST_KIND } from './list-kind';

export type ListType = 'dropdown' | 'dependent' | 'drillDown';

export interface List {
  id: string;
  name: string;
  description: string | null;
  type: ListType;
  createdBy: string;
  createdAt: string;
  updatedBy: string;
  updatedAt: string;
  /** The names of the field sets that use it. Only in the overview. */
  fieldSets?: string[];
}

/** A list with its values. */
export interface ListDetails extends List {
  columns: string[];
  rows: string[][];
}

/** What the user can change about a list. */
export interface ListContent {
  name: string;
  description: string;
  columns: string[];
  rows: string[][];
}

export const listTypes: { id: ListType; label: string; help: string }[] = [
  { id: 'dropdown', label: 'Dropdown', help: 'One set of values to choose from.' },
  {
    id: 'dependent',
    label: 'Dependent',
    help: 'The values on offer depend on what was chosen in another field.',
  },
  { id: 'drillDown', label: 'Drill-down', help: 'Values in levels, from general to specific.' },
];

/** The lists of one section. Provided by its routes. */
@Injectable()
export class ListsApi {
  private readonly http = inject(HttpClient);
  private readonly url = `/api/${inject(LIST_KIND).path}`;

  getAll() {
    return this.http.get<List[]>(this.url);
  }

  get(id: string) {
    return this.http.get<ListDetails>(`${this.url}/${encodeURIComponent(id)}`);
  }

  create(request: ListContent & { type: ListType }) {
    return this.http.post<ListDetails>(this.url, request);
  }

  /** Fails with 409 if the list has changed since `updatedAt`. */
  update(id: string, request: ListContent & { updatedAt: string }) {
    return this.http.put<ListDetails>(`${this.url}/${id}`, request);
  }

  delete(ids: string[]) {
    return this.http.post<void>(`${this.url}/delete`, { ids });
  }
}

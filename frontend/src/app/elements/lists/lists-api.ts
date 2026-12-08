import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';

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
}

export interface ListDetails {
  name: string;
  description: string;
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

@Injectable({ providedIn: 'root' })
export class ListsApi {
  private readonly http = inject(HttpClient);

  getAll() {
    return this.http.get<List[]>('/api/lists');
  }

  create(request: ListDetails & { type: ListType }) {
    return this.http.post<List>('/api/lists', request);
  }

  update(id: string, request: ListDetails) {
    return this.http.put<List>(`/api/lists/${id}`, request);
  }

  delete(ids: string[]) {
    return this.http.post<void>('/api/lists/delete', { ids });
  }
}

import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Field } from './fields';

/** A list that a field set uses. */
export interface UsedList {
  id: string;
  kind: 'standard' | 'powered';
  name: string;
}

export interface FieldSet {
  id: string;
  name: string;
  description: string | null;
  createdBy: string;
  createdAt: string;
  updatedBy: string;
  updatedAt: string;
  fieldCount: number;
  lists: UsedList[];
}

/** What the user can change about a field set. */
export interface FieldSetContent {
  name: string;
  description: string;
  fields: Field[];
}

export type FieldSetDetails = Omit<FieldSet, 'fieldCount' | 'lists'> &
  Omit<FieldSetContent, 'description'> & { description: string | null };

/** The lists and patterns that fields can use. */
export interface FieldOptions {
  lists: (UsedList & { columns: string[] })[];
  patterns: { id: string; name: string }[];
}

@Injectable({ providedIn: 'root' })
export class FieldSetsApi {
  private readonly http = inject(HttpClient);

  getAll() {
    return this.http.get<FieldSet[]>('/api/field-sets');
  }

  get(id: string) {
    return this.http.get<FieldSetDetails>(`/api/field-sets/${encodeURIComponent(id)}`);
  }

  options() {
    return this.http.get<FieldOptions>('/api/field-sets/options');
  }

  create(request: FieldSetContent) {
    return this.http.post<FieldSetDetails>('/api/field-sets', request);
  }

  /** Fails with 409 if the field set has changed since `updatedAt`. */
  update(id: string, request: FieldSetContent & { updatedAt: string }) {
    return this.http.put<FieldSetDetails>(`/api/field-sets/${id}`, request);
  }

  delete(ids: string[]) {
    return this.http.post<void>('/api/field-sets/delete', { ids });
  }
}

/** The address of a list's page. */
export function listLink(list: UsedList) {
  return ['/app/elements', list.kind === 'powered' ? 'powered-lists' : 'lists', list.id];
}

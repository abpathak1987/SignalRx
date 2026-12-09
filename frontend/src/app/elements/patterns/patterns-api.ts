import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { PatternElement } from './pattern-elements';

export interface Pattern {
  id: string;
  name: string;
  description: string | null;
  updatedAt: string;
}

/** What the user can change about a pattern. */
export interface PatternContent {
  name: string;
  description: string;
  elements: PatternElement[];
  /** Empty for none. */
  delimiter: string;
  isUnlocked: boolean;
  requiresUniqueness: boolean;
}

export type PatternDetails = Pattern & Omit<PatternContent, 'description'>;

@Injectable({ providedIn: 'root' })
export class PatternsApi {
  private readonly http = inject(HttpClient);

  getAll() {
    return this.http.get<Pattern[]>('/api/patterns');
  }

  get(id: string) {
    return this.http.get<PatternDetails>(`/api/patterns/${encodeURIComponent(id)}`);
  }

  create(request: PatternContent) {
    return this.http.post<PatternDetails>('/api/patterns', request);
  }

  /** Fails with 409 if the pattern has changed since `updatedAt`. */
  update(id: string, request: PatternContent & { updatedAt: string }) {
    return this.http.put<PatternDetails>(`/api/patterns/${id}`, request);
  }

  delete(ids: string[]) {
    return this.http.post<void>('/api/patterns/delete', { ids });
  }
}

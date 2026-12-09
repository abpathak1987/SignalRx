import { InjectionToken } from '@angular/core';

/** A section with lists. The sections share their pages, but each has its own lists. */
export interface ListKind {
  id: 'standard' | 'powered';
  /** The last part of the address, both of the pages and of the API. */
  path: string;
  heading: string;
  /** What one is called within a sentence. The plural adds an "s". */
  noun: string;
  /** The path data of the heading's icon. */
  icon: string;
}

export const standardLists: ListKind = {
  id: 'standard',
  path: 'lists',
  heading: 'Lists',
  noun: 'list',
  icon: 'M9 6h11M9 12h11M9 18h11M4 6h1M4 12h1M4 18h1',
};

export const poweredLists: ListKind = {
  id: 'powered',
  path: 'powered-lists',
  heading: 'Powered lists',
  noun: 'powered list',
  icon: 'M13 3 5 14h6l-1 7 8-11h-6z',
};

/** The section that the page belongs to. Its routes provide it. */
export const LIST_KIND = new InjectionToken<ListKind>('LIST_KIND');

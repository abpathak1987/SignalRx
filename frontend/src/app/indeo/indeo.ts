import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Subscription } from 'rxjs';
import { poweredLists, standardLists } from '../elements/lists/list-kind';
import { ListType } from '../elements/lists/lists-api';
import { Field } from '../elements/field-sets/fields';
import { PatternContent } from '../elements/patterns/patterns-api';
import { toFormErrors } from '../shared/form-errors';

/** A list that the user has open, or that Indeo offers. */
export interface IndeoList {
  kind: 'standard' | 'powered';
  /** Null if it was never saved. */
  id: string | null;
  name: string;
  description: string | null;
  type: ListType;
  columns: string[];
  rows: string[][];
}

/** The same for a pattern. */
export interface IndeoPattern extends Omit<PatternContent, 'description'> {
  kind: 'pattern';
  id: string | null;
  description: string | null;
}

/** The same for a field set. */
export interface IndeoFieldSet {
  kind: 'fieldSet';
  id: string | null;
  name: string;
  description: string | null;
  fields: Field[];
}

export type IndeoContent = IndeoList | IndeoPattern | IndeoFieldSet;

/** `updatedAt` is the saved version that the draft is based on, or null if it is based on the open page. */
export type IndeoDraft<T extends IndeoContent = IndeoContent> = T & { updatedAt: string | null };

interface Answer {
  answer: string;
  /** Whether the draft is something new, rather than a change to what exists. */
  isNew: boolean;
  list: IndeoDraft<IndeoList> | null;
  pattern: Omit<IndeoDraft<IndeoPattern>, 'kind'> | null;
  fieldSet: Omit<IndeoDraft<IndeoFieldSet>, 'kind'> | null;
}

/** A question and, once it is there, its answer or what went wrong. */
export interface Turn {
  question: string;
  answer?: string;
  error?: string;
  draft?: IndeoDraft;
  /** Opened: it is on the page. Waiting: the user can open it. Outdated: what it changes is different now. */
  draftState?: 'opened' | 'waiting' | 'outdated';
}

/** A page that Indeo can fill in, while it is open. */
export interface IndeoPage {
  /** What is on the page, with changes that are not saved yet. Null while that cannot be changed. */
  openContent(): IndeoContent | null;
  /** Puts a draft of the page's own kind on it, without saving. */
  showDraft(draft: IndeoDraft): void;
  canLeave(): boolean | Promise<boolean>;
}

const paths: Record<IndeoContent['kind'], string> = {
  standard: standardLists.path,
  powered: poweredLists.path,
  pattern: 'patterns',
  fieldSet: 'field-sets',
};

const MAX_EARLIER = 10; // The API accepts no more.

/** The conversation with the assistant. It offers drafts; only the user saves, on the normal page. */
@Injectable({ providedIn: 'root' })
export class Indeo {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);

  readonly isEnabled = signal(false);
  readonly isConnected = signal(false);
  readonly isOpen = signal(false);
  readonly turns = signal<Turn[]>([]);
  readonly busy = computed(() => {
    const last = this.turns().at(-1);
    return !!last && last.answer === undefined && last.error === undefined;
  });

  private page: IndeoPage | null = null;
  private nextDraft: IndeoDraft | null = null;
  private request?: Subscription;

  loadStatus() {
    this.http.get<{ isEnabled: boolean; isConnected: boolean }>('/api/indeo').subscribe({
      next: ({ isEnabled, isConnected }) => {
        this.isEnabled.set(isEnabled);
        this.isConnected.set(isConnected);
      },
      // The app works without the assistant.
      error: () => this.isEnabled.set(false),
    });
  }

  /** For the constructor of a page that Indeo can fill in. */
  register(page: IndeoPage) {
    this.page = page;
    inject(DestroyRef).onDestroy(() => {
      if (this.page === page) this.page = null;
    });
  }

  ask(question: string) {
    if (this.busy()) return;
    const earlier = this.turns()
      .filter(({ answer }) => answer)
      .slice(-MAX_EARLIER)
      .map(({ question, answer }) => ({ question, answer }));
    const content = this.page?.openContent() ?? null;
    // An untouched page for something new says nothing about what the user wants.
    const open = content && isBlank(content) ? null : content;
    const openList = open?.kind === 'standard' || open?.kind === 'powered' ? open : null;
    const openPattern = open?.kind === 'pattern' ? open : null;
    const openFieldSet = open?.kind === 'fieldSet' ? open : null;
    const url = this.router.url;

    this.turns.update((turns) => [...turns, { question }]);
    this.request = this.http
      .post<Answer>('/api/indeo', { question, earlier, openList, openPattern, openFieldSet })
      .subscribe({
        next: ({ answer, isNew, list, pattern, fieldSet }) => {
          const draft: IndeoDraft | null =
            list ??
            (pattern && { ...pattern, kind: 'pattern' }) ??
            (fieldSet && { ...fieldSet, kind: 'fieldSet' });
          this.updateLast({ answer });
          if (!draft) return;
          if (!isNew && !draft.updatedAt) {
            this.changeOpenPage(draft, open);
            return;
          }
          this.updateLast({ draft, draftState: 'waiting' });
          // Someone who went to another page in the meantime is busy there.
          if (this.router.url === url) void this.openDraft(this.turns().at(-1)!);
        },
        error: (error: HttpErrorResponse) => this.updateLast({ error: toMessage(error) }),
      });
  }

  /** Asks the last question again, after an error. */
  retry() {
    const last = this.turns().at(-1);
    if (!last?.error) return;
    this.turns.update((turns) => turns.slice(0, -1));
    this.ask(last.question);
  }

  /** Shows a draft on its page. The user may prefer to stay where they have unsaved changes. */
  async openDraft(turn: Turn) {
    const draft = turn.draft!;
    const page = this.page;
    const open = page?.openContent();
    let opened: boolean;
    if (page && open && open.kind === draft.kind && open.id === draft.id) {
      opened = await page.canLeave();
      if (opened) page.showDraft(draft);
    } else {
      this.nextDraft = draft;
      opened = await this.router.navigate([
        '/app/elements',
        paths[draft.kind],
        draft.id ?? 'create',
      ]);
      if (!opened) this.nextDraft = null;
    }
    if (!opened) return;
    this.turns.update((turns) =>
      turns.map((other) => (other.draft === draft ? { ...other, draftState: 'opened' } : other)),
    );
    this.uncoverPage();
  }

  /** The draft that the page was opened for, if any. */
  takeDraft<T extends IndeoContent>(kind: T['kind'], id: string | null) {
    const draft = this.nextDraft;
    this.nextDraft = null;
    return draft?.kind === kind && draft.id === id ? (draft as unknown as IndeoDraft<T>) : null;
  }

  /** Forgets the conversation, and stops working on an answer. */
  clear() {
    this.request?.unsubscribe();
    this.turns.set([]);
    this.nextDraft = null;
  }

  /** Leaves nothing behind for the next person who logs in. */
  reset() {
    this.clear();
    this.isOpen.set(false);
    this.isEnabled.set(false);
    this.isConnected.set(false);
  }

  /** Puts changes on the open page, unless the user changed it since they asked. */
  private changeOpenPage(draft: IndeoDraft, asked: IndeoContent | null) {
    const page = this.page;
    const isSame = JSON.stringify(page?.openContent() ?? null) === JSON.stringify(asked);
    if (!page || !isSame) {
      this.updateLast({ draft, draftState: 'outdated' });
      return;
    }
    page.showDraft(draft);
    this.updateLast({ draft, draftState: 'opened' });
    this.uncoverPage();
  }

  private updateLast(change: Partial<Turn>) {
    this.turns.update((turns) => turns.with(-1, { ...turns.at(-1)!, ...change }));
  }

  // Keep the width equal to the one in indeo-panel.scss, below which the panel covers the page.
  private uncoverPage() {
    if (window.innerWidth <= 1100) this.isOpen.set(false);
  }
}

function isBlank(content: IndeoContent) {
  const parts =
    content.kind === 'pattern'
      ? content.elements
      : content.kind === 'fieldSet'
        ? content.fields
        : content.rows;
  return !content.id && !content.name && !parts.length;
}

function toMessage(error: HttpErrorResponse) {
  // The API explains why the assistant cannot answer, also when that is not the user's fault.
  if (error.status === 503 && error.error?.title) return error.error.title as string;
  const { form, fields } = toFormErrors(error);
  return form ?? Object.values(fields)[0];
}

import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import {
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  input,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { Router } from '@angular/router';
import { Subscription } from 'rxjs';
import { Indeo, IndeoDraft, IndeoList, IndeoPage } from '../../indeo/indeo';
import { Breadcrumbs } from '../../shared/breadcrumbs';
import { FormErrors, toFormErrors } from '../../shared/form-errors';
import { HasUnsavedChanges, UnsavedChanges } from '../../shared/unsaved-changes';
import { ListGrid } from './list-grid';
import { LIST_KIND } from './list-kind';
import { ListSettings } from './list-settings';
import { ListValues, countColumns, countRows, fitToType, withoutEmptyEnd } from './list-values';
import { ListDetails, ListType, ListsApi, listTypes } from './lists-api';

/** Creates a list with its values, or changes an existing one. */
@Component({
  selector: 'app-list-editor',
  imports: [Breadcrumbs, DatePipe, ListGrid, ListSettings, UnsavedChanges],
  templateUrl: './list-editor.html',
  styleUrl: './list-editor.scss',
})
export class ListEditor implements HasUnsavedChanges, IndeoPage {
  private readonly api = inject(ListsApi);
  private readonly router = inject(Router);
  private readonly indeo = inject(Indeo);
  protected readonly kind = inject(LIST_KIND);
  protected readonly overviewLink = `/app/elements/${this.kind.path}`;

  /** From the address. Undefined for a new list. */
  readonly id = input<string>();

  protected readonly types = listTypes;
  /** The list as the API last returned it, or null if it was never saved. */
  protected readonly list = signal<ListDetails | null>(null);
  protected readonly loading = signal(false);
  protected readonly loadError = signal<'missing' | 'failed' | null>(null);

  protected readonly name = signal('');
  protected readonly description = signal('');
  protected readonly type = signal<ListType>('dropdown');
  protected readonly values = signal<ListValues>({ columns: ['Column 1'], rows: [] });
  protected readonly columnCount = computed(() => countColumns(this.values()));
  protected readonly rowCount = computed(() => countRows(this.values()));
  protected readonly typeLabel = computed(
    () => listTypes.find(({ id }) => id === this.type())!.label,
  );

  private readonly draft = computed(() => ({
    name: this.name(),
    description: this.description(),
    type: this.type(),
    ...withoutEmptyEnd(this.values(), this.type()),
  }));
  private readonly unchanged = signal(JSON.stringify(this.draft()));
  protected readonly changed = computed(() => JSON.stringify(this.draft()) !== this.unchanged());

  protected readonly busy = signal(false);
  protected readonly errors = signal<FormErrors>({ fields: {} });
  /** Everything that is wrong, except the name, which has its own message. */
  protected readonly messages = computed(() => {
    const { form, fields } = this.errors();
    const others = Object.entries(fields).filter(([field]) => field !== 'name');
    return [...(form ? [form] : []), ...others.map(([, message]) => message)];
  });
  protected readonly invalidRows = computed(
    () =>
      new Set(
        Object.keys(this.errors().fields)
          .map((field) => /^rows\[(\d+)\]$/.exec(field)?.[1])
          .filter((index) => index !== undefined)
          .map(Number),
      ),
  );

  protected readonly settingsOpen = signal(false);
  private readonly unsavedChanges = viewChild.required(UnsavedChanges);

  private loadRequest?: Subscription;
  /** What Indeo wants to show here once the list is loaded. */
  private nextDraft: IndeoDraft<IndeoList> | null = null;

  constructor() {
    // Going from one list straight to another keeps the page and only changes the id.
    effect(() => {
      const id = this.id() ?? null;
      untracked(() => {
        this.nextDraft = this.indeo.takeDraft<IndeoList>(this.kind.id, id);
        this.load();
      });
    });
    this.indeo.register(this);
    inject(DestroyRef).onDestroy(() => this.loadRequest?.unsubscribe());
  }

  protected load() {
    this.loadRequest?.unsubscribe();
    const id = this.id();
    if (!id) {
      this.showNextDraft();
      return;
    }
    this.loading.set(true);
    this.loadError.set(null);
    this.errors.set({ fields: {} });
    this.loadRequest = this.api.get(id).subscribe({
      next: (list) => {
        this.show(list);
        this.showNextDraft();
        this.loading.set(false);
      },
      error: (error: HttpErrorResponse) => {
        this.loadError.set(error.status === 404 ? 'missing' : 'failed');
        this.loading.set(false);
      },
    });
  }

  protected changeType(type: ListType) {
    this.type.set(type);
    this.values.update((values) => fitToType(values, type));
  }

  protected applySettings(description: string) {
    this.description.set(description);
    this.settingsOpen.set(false);
  }

  protected save() {
    if (this.busy() || !this.changed()) return;
    this.busy.set(true);
    this.errors.set({ fields: {} });
    const list = this.list();
    const { type, ...content } = this.draft();
    const request = list
      ? this.api.update(list.id, { ...content, updatedAt: list.updatedAt })
      : this.api.create({ ...content, type });
    request.subscribe({
      next: (saved) => {
        this.show(saved);
        this.busy.set(false);
        // The new list has its own address, so that reloading the page shows it again.
        if (!list) {
          void this.router.navigate([this.overviewLink, saved.id], { replaceUrl: true });
        }
      },
      error: (error: HttpErrorResponse) => {
        this.errors.set(
          error.status === 404
            ? { form: `Someone else has deleted this ${this.kind.noun}.`, fields: {} }
            : toFormErrors(error),
        );
        this.busy.set(false);
      },
    });
  }

  canLeave() {
    return !this.changed() || this.unsavedChanges().ask();
  }

  openContent(): IndeoList | null {
    if (this.loading() || this.loadError() || this.busy()) return null;
    return { id: this.list()?.id ?? null, kind: this.kind.id, ...this.draft() };
  }

  showDraft(draft: IndeoDraft<IndeoList>) {
    const { updatedAt } = draft;
    // Saving then fails if someone has changed the list since Indeo read it.
    if (updatedAt) this.list.update((list) => list && { ...list, updatedAt });
    this.name.set(draft.name);
    this.description.set(draft.description ?? '');
    this.type.set(draft.type);
    this.values.set({ columns: draft.columns, rows: draft.rows });
    this.errors.set({ fields: {} });
  }

  private showNextDraft() {
    if (this.nextDraft) this.showDraft(this.nextDraft);
    this.nextDraft = null;
  }

  private show(list: ListDetails) {
    this.list.set(list);
    this.name.set(list.name);
    this.description.set(list.description ?? '');
    this.type.set(list.type);
    this.values.set({ columns: list.columns, rows: list.rows });
    this.unchanged.set(JSON.stringify(this.draft()));
  }
}

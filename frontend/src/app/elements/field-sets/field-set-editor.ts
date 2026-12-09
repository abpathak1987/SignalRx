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
import { Subscription, forkJoin, of } from 'rxjs';
import { Indeo, IndeoDraft, IndeoFieldSet, IndeoPage } from '../../indeo/indeo';
import { Breadcrumbs } from '../../shared/breadcrumbs';
import { Dialog } from '../../shared/dialog';
import { FormErrors, toFormErrors } from '../../shared/form-errors';
import { HasUnsavedChanges, UnsavedChanges } from '../../shared/unsaved-changes';
import { example } from '../patterns/pattern-elements';
import { FieldDrawer } from './field-drawer';
import { FieldOptions, FieldSetContent, FieldSetDetails, FieldSetsApi } from './field-sets-api';
import {
  Field,
  FieldType,
  MAX_FIELDS,
  delimiters,
  fieldTypes,
  newField,
  renameReferences,
  typeLabel,
} from './fields';

const OVERVIEW = '/app/elements/field-sets';

/** Creates a field set, or changes an existing one. */
@Component({
  selector: 'app-field-set-editor',
  imports: [Breadcrumbs, DatePipe, Dialog, FieldDrawer, UnsavedChanges],
  templateUrl: './field-set-editor.html',
  styleUrls: ['../../shared/overview.scss', './field-set-editor.scss'],
})
export class FieldSetEditor implements HasUnsavedChanges, IndeoPage {
  private readonly api = inject(FieldSetsApi);
  private readonly router = inject(Router);
  private readonly indeo = inject(Indeo);

  /** From the address. Undefined for a new field set. */
  readonly id = input<string>();

  protected readonly overviewLink = OVERVIEW;
  protected readonly types = fieldTypes;
  protected readonly typeLabel = typeLabel;
  protected readonly maxFields = MAX_FIELDS;

  /** The field set as the API last returned it, or null if it was never saved. */
  protected readonly fieldSet = signal<FieldSetDetails | null>(null);
  protected readonly options = signal<FieldOptions>({ lists: [], patterns: [] });
  protected readonly loading = signal(false);
  protected readonly loadError = signal<'missing' | 'failed' | null>(null);

  protected readonly draft = signal<FieldSetContent>({ name: '', description: '', fields: [] });
  private readonly unchanged = signal(JSON.stringify(this.draft()));
  protected readonly changed = computed(() => JSON.stringify(this.draft()) !== this.unchanged());

  protected readonly search = signal('');
  protected readonly typeFilter = signal<FieldType | ''>('');
  protected readonly isFiltered = computed(() => !!this.search().trim() || !!this.typeFilter());
  /** The fields that match the search, with their place in the set. */
  protected readonly visible = computed(() => {
    const search = this.search().trim().toLowerCase();
    const type = this.typeFilter();
    return this.draft()
      .fields.map((field, index) => ({ field, index }))
      .filter(
        ({ field }) =>
          (!type || field.type === type) &&
          `${field.name}\n${field.description ?? ''}`.toLowerCase().includes(search),
      );
  });

  /** The field in the drawer. Its index is null for a new one. */
  protected readonly editing = signal<{ index: number | null; field: Field } | null>(null);
  protected readonly otherFields = computed(() => {
    const editing = this.editing();
    return this.draft().fields.filter((_, index) => index !== editing?.index);
  });
  protected readonly settingsOpen = signal(false);

  protected readonly busy = signal(false);
  protected readonly errors = signal<FormErrors>({ fields: {} });
  /** What is wrong with the field set as a whole. The name and the fields have their own messages. */
  protected readonly messages = computed(() => {
    const { form, fields } = this.errors();
    const others = Object.entries(fields).filter(
      ([field]) => !/^(name|fields\[\d+\])$/.test(field),
    );
    return [...(form ? [form] : []), ...others.map(([, message]) => message)];
  });

  private readonly unsavedChanges = viewChild.required(UnsavedChanges);
  private loadRequest?: Subscription;
  /** What Indeo wants to show here once the field set is loaded. */
  private nextDraft: IndeoDraft<IndeoFieldSet> | null = null;

  constructor() {
    // Going from one field set straight to another keeps the page and only changes the id.
    effect(() => {
      const id = this.id() ?? null;
      untracked(() => {
        this.nextDraft = this.indeo.takeDraft<IndeoFieldSet>('fieldSet', id);
        this.load();
      });
    });
    this.indeo.register(this);
    inject(DestroyRef).onDestroy(() => this.loadRequest?.unsubscribe());
  }

  protected load() {
    this.loadRequest?.unsubscribe();
    const id = this.id();
    this.loading.set(true);
    this.loadError.set(null);
    this.errors.set({ fields: {} });
    this.loadRequest = forkJoin([this.api.options(), id ? this.api.get(id) : of(null)]).subscribe({
      next: ([options, fieldSet]) => {
        this.options.set(options);
        if (fieldSet) this.show(fieldSet);
        if (this.nextDraft) this.showDraft(this.nextDraft);
        this.nextDraft = null;
        this.loading.set(false);
      },
      error: (error: HttpErrorResponse) => {
        this.loadError.set(error.status === 404 ? 'missing' : 'failed');
        this.loading.set(false);
      },
    });
  }

  protected change(changes: Partial<FieldSetContent>) {
    this.draft.update((draft) => ({ ...draft, ...changes }));
  }

  protected addField() {
    this.editing.set({ index: null, field: newField() });
  }

  protected editField(index: number) {
    this.editing.set({ index, field: this.draft().fields[index] });
  }

  protected applyField(field: Field) {
    const { index } = this.editing()!;
    let fields = this.draft().fields;
    if (index === null) {
      fields = [...fields, field];
    } else {
      fields = renameReferences(fields.with(index, field), fields[index].name, field.name);
    }
    this.changeFields(fields);
    this.editing.set(null);
  }

  protected move(index: number, by: -1 | 1) {
    const { fields } = this.draft();
    this.changeFields(fields.toSpliced(index, 1).toSpliced(index + by, 0, fields[index]));
  }

  protected remove(index: number) {
    this.changeFields(this.draft().fields.toSpliced(index, 1));
  }

  protected applySettings(description: string) {
    this.change({ description });
    this.settingsOpen.set(false);
  }

  /** What else there is to know about a field, in a few words. */
  protected details(field: Field) {
    switch (field.type) {
      case 'date':
        return `${field.format.toUpperCase()}, such as ${example({ type: 'date', format: field.format })}`;
      case 'list': {
        const list = this.options().lists.find(({ id }) => id === field.listId);
        if (!list) return 'A list that does not exist any more';
        return field.column ? `${list.name}, column ${field.column}` : list.name;
      }
      case 'constant':
        return field.value;
      case 'autoNumber':
        return `From ${String(field.start ?? 0).padStart(field.digits ?? 1, '0')}`;
      case 'autofill':
        return (
          this.options().patterns.find(({ id }) => id === field.patternId)?.name ??
          'A pattern that does not exist any more'
        );
      case 'concatenation': {
        const delimiter = delimiters.find(({ value }) => value === field.delimiter);
        const joined = field.fields.join(', ');
        return field.delimiter ? `${joined}, with ${delimiter?.label.toLowerCase()}` : joined;
      }
      default:
        return '';
    }
  }

  protected save() {
    if (this.busy() || !this.changed()) return;
    this.busy.set(true);
    this.errors.set({ fields: {} });
    const fieldSet = this.fieldSet();
    const request = fieldSet
      ? this.api.update(fieldSet.id, { ...this.draft(), updatedAt: fieldSet.updatedAt })
      : this.api.create(this.draft());
    request.subscribe({
      next: (saved) => {
        this.show(saved);
        this.busy.set(false);
        // The new field set has its own address, so that reloading the page shows it again.
        if (!fieldSet) void this.router.navigate([OVERVIEW, saved.id], { replaceUrl: true });
      },
      error: (error: HttpErrorResponse) => {
        this.errors.set(
          error.status === 404
            ? { form: 'Someone else has deleted this field set.', fields: {} }
            : toFormErrors(error),
        );
        // Every field with an error shows, also those that the search hides.
        if (error.status === 400) {
          this.search.set('');
          this.typeFilter.set('');
        }
        this.busy.set(false);
      },
    });
  }

  canLeave() {
    return !this.changed() || this.unsavedChanges().ask();
  }

  openContent(): IndeoFieldSet | null {
    if (this.loading() || this.loadError() || this.busy()) return null;
    const { description, ...content } = this.draft();
    return {
      kind: 'fieldSet',
      id: this.fieldSet()?.id ?? null,
      ...content,
      description: description || null,
    };
  }

  showDraft(draft: IndeoDraft<IndeoFieldSet>) {
    const { updatedAt } = draft;
    // Saving then fails if someone has changed the field set since Indeo read it.
    if (updatedAt) this.fieldSet.update((set) => set && { ...set, updatedAt });
    this.draft.set({
      name: draft.name,
      description: draft.description ?? '',
      fields: draft.fields,
    });
    this.errors.set({ fields: {} });
    this.editing.set(null);
    // Options may be new, such as a list that Indeo was asked to use after it was created.
    this.api.options().subscribe({ next: (options) => this.options.set(options) });
  }

  /** For changes after which the errors would be at the wrong fields. */
  private changeFields(fields: Field[]) {
    this.change({ fields });
    this.errors.set({ fields: {} });
  }

  private show(fieldSet: FieldSetDetails) {
    this.fieldSet.set(fieldSet);
    this.draft.set({
      name: fieldSet.name,
      description: fieldSet.description ?? '',
      fields: fieldSet.fields,
    });
    this.unchanged.set(JSON.stringify(this.draft()));
  }
}

import { Component, computed, input, linkedSignal, output } from '@angular/core';
import { Drawer } from '../../shared/drawer';
import { example } from '../patterns/pattern-elements';
import { FieldOptions } from './field-sets-api';
import {
  Field,
  FieldType,
  dateFormats,
  delimiters,
  fieldTypes,
  findFieldError,
  withType,
} from './fields';

/** Adds a field to a field set, or changes one. The page saves it together with the others. */
@Component({
  selector: 'app-field-drawer',
  imports: [Drawer],
  templateUrl: './field-drawer.html',
  styleUrl: './field-drawer.scss',
})
export class FieldDrawer {
  readonly field = input.required<Field>();
  /** The set's other fields. */
  readonly others = input.required<Field[]>();
  readonly options = input.required<FieldOptions>();
  readonly isNew = input(false);
  readonly applied = output<Field>();
  readonly closed = output();

  protected readonly types = fieldTypes;
  protected readonly delimiters = delimiters;
  protected readonly formats = dateFormats.map((format) => ({
    value: format,
    label: `${format.toUpperCase()} (${example({ type: 'date', format })})`,
  }));

  protected readonly draft = linkedSignal(() => this.field());
  /** Shown once the user tries to apply. */
  protected readonly error = linkedSignal<Field, string | null>({
    source: () => this.field(),
    computation: () => null,
  });
  protected readonly standardLists = computed(() =>
    this.options().lists.filter(({ kind }) => kind === 'standard'),
  );
  protected readonly poweredLists = computed(() =>
    this.options().lists.filter(({ kind }) => kind === 'powered'),
  );
  protected readonly columns = computed(() => {
    const draft = this.draft();
    if (draft.type !== 'list') return [];
    return this.options().lists.find(({ id }) => id === draft.listId)?.columns ?? [];
  });
  /** The fields that a concatenation can still add. */
  protected readonly joinable = computed(() => {
    const draft = this.draft();
    const chosen = draft.type === 'concatenation' ? draft.fields : [];
    return this.others()
      .map(({ name }) => name)
      .filter((name) => !chosen.includes(name));
  });

  protected change(changes: Partial<Field>) {
    this.draft.update((field) => ({ ...field, ...changes }) as Field);
    this.error.set(null);
  }

  protected changeType(type: FieldType) {
    this.draft.update((field) => withType(field, type));
    this.error.set(null);
  }

  protected chooseList(listId: string) {
    const columns = this.options().lists.find(({ id }) => id === listId)?.columns ?? [];
    this.change({ listId: listId || null, column: columns.length > 1 ? columns[0] : null });
  }

  protected join(name: string) {
    const draft = this.draft();
    if (draft.type === 'concatenation' && name) this.change({ fields: [...draft.fields, name] });
  }

  protected unjoin(index: number) {
    const draft = this.draft();
    if (draft.type === 'concatenation') this.change({ fields: draft.fields.toSpliced(index, 1) });
  }

  /** A whole number that the API can read, or null if the input is empty. */
  protected number(event: Event) {
    const value = (event.target as HTMLInputElement).valueAsNumber;
    return Number.isNaN(value) ? null : Math.trunc(Math.min(Math.max(value, -1), 1_000_000_000));
  }

  protected apply(event: Event) {
    event.preventDefault();
    const field = this.draft();
    const error = findFieldError(field, this.others());
    this.error.set(error);
    if (error) return;
    const description = field.description?.trim() || null;
    this.applied.emit({ ...field, name: field.name.trim(), description });
  }
}

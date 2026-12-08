import { Component, computed, input, output, signal, viewChild } from '@angular/core';
import { Popover } from './popover';

export interface Column {
  id: string;
  label: string;
  /** Whether the table shows the column until the user chooses otherwise. */
  isDefault: boolean;
}

/** Lets the user choose a table's columns. Nothing changes until they apply it. */
@Component({
  selector: 'app-column-picker',
  imports: [Popover],
  templateUrl: './column-picker.html',
  styleUrl: './column-picker.scss',
})
export class ColumnPicker {
  readonly columns = input.required<Column[]>();
  /** The ids of the columns that the table shows. */
  readonly selected = input.required<ReadonlySet<string>>();
  readonly applied = output<ReadonlySet<string>>();

  private readonly popover = viewChild.required(Popover);
  protected readonly draft = signal<ReadonlySet<string>>(new Set());
  protected readonly all = computed(() => this.draft().size === this.columns().length);
  protected readonly canApply = computed(() => {
    const draft = this.draft();
    const selected = this.selected();
    return (
      draft.size > 0 && (draft.size !== selected.size || [...draft].some((id) => !selected.has(id)))
    );
  });

  protected start() {
    this.draft.set(new Set(this.selected()));
  }

  protected toggle(id: string) {
    this.draft.update((draft) => {
      const next = new Set(draft);
      if (!next.delete(id)) next.add(id);
      return next;
    });
  }

  protected toggleAll() {
    this.draft.set(new Set(this.all() ? [] : this.columns().map(({ id }) => id)));
  }

  protected reset() {
    this.draft.set(defaultColumns(this.columns()));
  }

  protected apply() {
    this.applied.emit(this.draft());
    this.popover().close();
  }

  protected cancel() {
    this.popover().close();
  }
}

export function defaultColumns(columns: Column[]): ReadonlySet<string> {
  return new Set(columns.filter(({ isDefault }) => isDefault).map(({ id }) => id));
}

/** Reads the user's choice from this browser. Ignores columns that no longer exist. */
export function loadColumns(key: string, columns: Column[]): ReadonlySet<string> {
  const saved = localStorage.getItem(key)?.split(',') ?? [];
  const known = columns.filter(({ id }) => saved.includes(id)).map(({ id }) => id);
  return known.length ? new Set(known) : defaultColumns(columns);
}

export function saveColumns(key: string, selected: ReadonlySet<string>) {
  localStorage.setItem(key, [...selected].join(','));
}

import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { Column, ColumnPicker, loadColumns, saveColumns } from '../../shared/column-picker';
import { Dialog } from '../../shared/dialog';
import { PageHeader } from '../../shared/page-header';
import { Popover } from '../../shared/popover';
import { ListForm } from './list-form';
import { List, ListType, ListsApi, listTypes } from './lists-api';

const COLUMNS_KEY = 'signalrx.lists.columns';

type SortKey = 'name' | 'createdAt' | 'updatedAt' | 'type';

interface ListColumn extends Column {
  sortKey?: SortKey;
}

const columns: ListColumn[] = [
  { id: 'name', label: 'Name', isDefault: true, sortKey: 'name' },
  { id: 'createdBy', label: 'Created by', isDefault: false },
  { id: 'createdAt', label: 'Created date', isDefault: false, sortKey: 'createdAt' },
  { id: 'updatedBy', label: 'Updated by', isDefault: true },
  { id: 'updatedAt', label: 'Updated date', isDefault: true, sortKey: 'updatedAt' },
  { id: 'type', label: 'Type', isDefault: true, sortKey: 'type' },
  // How many of each use the list. Empty until those pages exist.
  { id: 'fieldSets', label: 'Field sets', isDefault: true },
  { id: 'templates', label: 'Templates', isDefault: true },
];

/** The overview of the workspace's lists. */
@Component({
  selector: 'app-lists',
  imports: [ColumnPicker, DatePipe, Dialog, ListForm, PageHeader, Popover],
  templateUrl: './lists.html',
  styleUrl: './lists.scss',
})
export class Lists {
  private readonly api = inject(ListsApi);

  protected readonly columns = columns;
  protected readonly tabs: { id: ListType | null; label: string }[] = [
    { id: null, label: 'All lists' },
    ...listTypes,
  ];

  /** Null until the lists have loaded. */
  protected readonly lists = signal<List[] | null>(null);
  protected readonly loadFailed = signal(false);

  protected readonly search = signal('');
  protected readonly type = signal<ListType | null>(null);
  protected readonly sort = signal<{ key: SortKey; descending: boolean }>({
    key: 'updatedAt',
    descending: true,
  });
  protected readonly shownColumnIds = signal(loadColumns(COLUMNS_KEY, columns));
  protected readonly shownColumns = computed(() =>
    columns.filter(({ id }) => this.shownColumnIds().has(id)),
  );

  protected readonly visible = computed(() => {
    const search = this.search().trim().toLowerCase();
    const type = this.type();
    const { key, descending } = this.sort();
    const value = (list: List) => (key === 'type' ? this.typeLabel(list.type) : list[key]);
    return (this.lists() ?? [])
      .filter(
        (list) =>
          (!type || list.type === type) &&
          `${list.name}\n${list.description ?? ''}`.toLowerCase().includes(search),
      )
      .sort(
        (a, b) =>
          value(a).localeCompare(value(b), undefined, { numeric: true }) * (descending ? -1 : 1),
      );
  });

  private readonly selectedIds = signal<ReadonlySet<string>>(new Set());
  /** Only rows that the user can see count as selected, so nothing hidden gets deleted. */
  protected readonly selected = computed(() =>
    this.visible().filter(({ id }) => this.selectedIds().has(id)),
  );
  protected readonly allSelected = computed(
    () => this.visible().length > 0 && this.selected().length === this.visible().length,
  );

  /** The open form: a list to edit, or null to create one. Undefined when closed. */
  protected readonly editing = signal<List | null | undefined>(undefined);
  /** The lists that the user is asked about deleting. */
  protected readonly deleting = signal<List[] | null>(null);
  protected readonly deleteBusy = signal(false);
  protected readonly deleteFailed = signal(false);

  constructor() {
    this.load();
  }

  protected load() {
    this.loadFailed.set(false);
    this.api.getAll().subscribe({
      next: (lists) => this.lists.set(lists),
      error: () => this.loadFailed.set(true),
    });
  }

  protected typeLabel(type: ListType) {
    return listTypes.find(({ id }) => id === type)!.label;
  }

  /** The year only matters for other years. */
  protected dateFormat(date: string) {
    return new Date(date).getFullYear() === new Date().getFullYear() ? 'MMM d' : 'MMM d, y';
  }

  protected sortBy(key: SortKey) {
    this.sort.update((sort) => ({
      key,
      // Names start at A, dates with the latest.
      descending: sort.key === key ? !sort.descending : key.endsWith('At'),
    }));
  }

  protected ariaSort(column: ListColumn) {
    if (!column.sortKey) return null;
    if (column.sortKey !== this.sort().key) return 'none';
    return this.sort().descending ? 'descending' : 'ascending';
  }

  protected applyColumns(selected: ReadonlySet<string>) {
    this.shownColumnIds.set(selected);
    saveColumns(COLUMNS_KEY, selected);
  }

  protected isSelected(list: List) {
    return this.selectedIds().has(list.id);
  }

  protected toggle(list: List) {
    this.selectedIds.update((ids) => {
      const next = new Set(ids);
      if (!next.delete(list.id)) next.add(list.id);
      return next;
    });
  }

  protected toggleAll() {
    this.selectedIds.set(new Set(this.allSelected() ? [] : this.visible().map(({ id }) => id)));
  }

  protected onSaved(saved: List) {
    this.lists.update((lists) => [saved, ...(lists ?? []).filter(({ id }) => id !== saved.id)]);
    this.editing.set(undefined);
  }

  protected askToDelete(lists: List[]) {
    this.deleteFailed.set(false);
    this.deleting.set(lists);
  }

  protected delete(lists: List[]) {
    if (this.deleteBusy()) return;
    const ids = new Set(lists.map(({ id }) => id));
    this.deleteBusy.set(true);
    this.deleteFailed.set(false);
    this.api.delete([...ids]).subscribe({
      next: () => {
        this.lists.update((all) => (all ?? []).filter(({ id }) => !ids.has(id)));
        this.deleting.set(null);
        this.deleteBusy.set(false);
      },
      error: () => {
        this.deleteFailed.set(true);
        this.deleteBusy.set(false);
      },
    });
  }
}

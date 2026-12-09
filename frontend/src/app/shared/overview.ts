import { HttpErrorResponse } from '@angular/common/http';
import { WritableSignal, computed, signal } from '@angular/core';
import { Observable } from 'rxjs';

export interface OverviewItem {
  id: string;
  name: string;
  description: string | null;
}

export interface Sort<Key extends string = string> {
  key: Key;
  descending: boolean;
}

interface Options<Item, Key extends string> {
  load: () => Observable<Item[]>;
  delete: (ids: string[]) => Observable<void>;
  sort: Sort<Key>;
  /** What to sort an item by. */
  sortValue: (item: Item, key: Key) => string;
  /** Which items to show, besides those that match the search. */
  filter?: (item: Item) => boolean;
}

/** What every overview page does with its records: load, search, sort, select and delete. */
export class Overview<Item extends OverviewItem, Key extends string> {
  /** Null until the items have loaded. */
  readonly items = signal<Item[] | null>(null);
  readonly loadFailed = signal(false);
  readonly search = signal('');
  readonly sort: WritableSignal<Sort<Key>>;

  readonly visible = computed(() => {
    const search = this.search().trim().toLowerCase();
    const { key, descending } = this.sort();
    const { sortValue, filter } = this.options;
    return (this.items() ?? [])
      .filter(
        (item) =>
          (!filter || filter(item)) &&
          `${item.name}\n${item.description ?? ''}`.toLowerCase().includes(search),
      )
      .sort(
        (a, b) =>
          sortValue(a, key).localeCompare(sortValue(b, key), undefined, { numeric: true }) *
          (descending ? -1 : 1),
      );
  });

  private readonly selectedIds = signal<ReadonlySet<string>>(new Set());
  /** Only rows that the user can see count as selected, so nothing hidden gets deleted. */
  readonly selected = computed(() => this.visible().filter(({ id }) => this.selectedIds().has(id)));
  readonly allSelected = computed(
    () => this.visible().length > 0 && this.selected().length === this.visible().length,
  );

  /** The items that the user is asked about deleting. */
  readonly deleting = signal<Item[] | null>(null);
  readonly deleteBusy = signal(false);
  /** Why the delete failed, or null. */
  readonly deleteError = signal<string | null>(null);

  constructor(private readonly options: Options<Item, Key>) {
    this.sort = signal(options.sort);
    this.load();
  }

  load() {
    this.loadFailed.set(false);
    this.options.load().subscribe({
      next: (items) => this.items.set(items),
      error: () => this.loadFailed.set(true),
    });
  }

  sortBy(key: Key) {
    this.sort.update((sort) => ({
      key,
      // Names start at A, dates with the latest.
      descending: sort.key === key ? !sort.descending : key.endsWith('At'),
    }));
  }

  isSelected(item: Item) {
    return this.selectedIds().has(item.id);
  }

  toggle(item: Item) {
    this.selectedIds.update((ids) => {
      const next = new Set(ids);
      if (!next.delete(item.id)) next.add(item.id);
      return next;
    });
  }

  toggleAll() {
    this.selectedIds.set(new Set(this.allSelected() ? [] : this.visible().map(({ id }) => id)));
  }

  askToDelete(items: Item[]) {
    this.deleteError.set(null);
    this.deleting.set(items);
  }

  delete() {
    const items = this.deleting();
    if (!items || this.deleteBusy()) return;
    const ids = new Set(items.map(({ id }) => id));
    this.deleteBusy.set(true);
    this.deleteError.set(null);
    this.options.delete([...ids]).subscribe({
      next: () => {
        this.items.update((all) => (all ?? []).filter(({ id }) => !ids.has(id)));
        this.deleting.set(null);
        this.deleteBusy.set(false);
      },
      error: (error: HttpErrorResponse) => {
        // Such as something that is still in use.
        this.deleteError.set(
          error.status === 409 && error.error?.title
            ? error.error.title
            : 'We could not delete it. Try again.',
        );
        this.deleteBusy.set(false);
      },
    });
  }
}

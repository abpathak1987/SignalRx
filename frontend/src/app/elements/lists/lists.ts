import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Column, ColumnPicker, loadColumns, saveColumns } from '../../shared/column-picker';
import { DeleteDialog } from '../../shared/delete-dialog';
import { Overview } from '../../shared/overview';
import { PageHeader } from '../../shared/page-header';
import { Popover } from '../../shared/popover';
import { SortHeader } from '../../shared/sort-header';
import { Timestamp } from '../../shared/timestamp';
import { LIST_KIND } from './list-kind';
import { List, ListType, ListsApi, listTypes } from './lists-api';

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

/** The overview of the workspace's lists in one section. */
@Component({
  selector: 'app-lists',
  imports: [ColumnPicker, DeleteDialog, PageHeader, Popover, RouterLink, SortHeader, Timestamp],
  templateUrl: './lists.html',
  styleUrls: ['../../shared/overview.scss', './lists.scss'],
})
export class Lists {
  private readonly api = inject(ListsApi);
  protected readonly kind = inject(LIST_KIND);
  private readonly columnsKey = `signalrx.${this.kind.path}.columns`;

  protected readonly columns = columns;
  protected readonly tabs: { id: ListType | null; label: string }[] = [
    { id: null, label: 'All lists' },
    ...listTypes,
  ];

  protected readonly type = signal<ListType | null>(null);
  protected readonly overview = new Overview<List, SortKey>({
    load: () => this.api.getAll(),
    delete: (ids) => this.api.delete(ids),
    sort: { key: 'updatedAt', descending: true },
    sortValue: (list, key) => (key === 'type' ? this.typeLabel(list.type) : list[key]),
    filter: (list) => !this.type() || list.type === this.type(),
  });

  protected readonly shownColumnIds = signal(loadColumns(this.columnsKey, columns));
  protected readonly shownColumns = computed(() =>
    columns.filter(({ id }) => this.shownColumnIds().has(id)),
  );

  protected typeLabel(type: ListType) {
    return listTypes.find(({ id }) => id === type)!.label;
  }

  protected applyColumns(selected: ReadonlySet<string>) {
    this.shownColumnIds.set(selected);
    saveColumns(this.columnsKey, selected);
  }
}

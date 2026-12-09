import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Column, ColumnPicker, loadColumns, saveColumns } from '../../shared/column-picker';
import { DeleteDialog } from '../../shared/delete-dialog';
import { Overview } from '../../shared/overview';
import { PageHeader } from '../../shared/page-header';
import { Popover } from '../../shared/popover';
import { SortHeader } from '../../shared/sort-header';
import { Timestamp } from '../../shared/timestamp';
import { FieldSet, FieldSetsApi, listLink } from './field-sets-api';

type SortKey = 'name' | 'createdAt' | 'updatedAt';

interface FieldSetColumn extends Column {
  sortKey?: SortKey;
}

const columns: FieldSetColumn[] = [
  { id: 'name', label: 'Name', isDefault: true, sortKey: 'name' },
  { id: 'createdBy', label: 'Created by', isDefault: false },
  { id: 'createdAt', label: 'Created date', isDefault: false, sortKey: 'createdAt' },
  { id: 'updatedBy', label: 'Updated by', isDefault: true },
  { id: 'updatedAt', label: 'Updated date', isDefault: true, sortKey: 'updatedAt' },
  { id: 'fields', label: 'Fields', isDefault: false },
  // Empty until those pages exist.
  { id: 'templates', label: 'Templates', isDefault: true },
  { id: 'lists', label: 'Lists', isDefault: true },
  { id: 'integrations', label: 'Integrations', isDefault: true },
];

const COLUMNS_KEY = 'signalrx.field-sets.columns';
/** How many lists a row shows before "Show more". */
const SHOWN_LISTS = 4;

/** The overview of the workspace's field sets. */
@Component({
  selector: 'app-field-sets',
  imports: [ColumnPicker, DeleteDialog, PageHeader, Popover, RouterLink, SortHeader, Timestamp],
  templateUrl: './field-sets.html',
  styleUrls: ['../../shared/overview.scss', './field-sets.scss'],
})
export class FieldSets {
  private readonly api = inject(FieldSetsApi);

  protected readonly columns = columns;
  protected readonly shownLists = SHOWN_LISTS;
  protected readonly listLink = listLink;
  protected readonly overview = new Overview<FieldSet, SortKey>({
    load: () => this.api.getAll(),
    delete: (ids) => this.api.delete(ids),
    sort: { key: 'updatedAt', descending: true },
    sortValue: (set, key) => set[key],
  });

  protected readonly shownColumnIds = signal(loadColumns(COLUMNS_KEY, columns));
  protected readonly shownColumns = computed(() =>
    columns.filter(({ id }) => this.shownColumnIds().has(id)),
  );
  /** The rows that show all their lists. */
  protected readonly expanded = signal<ReadonlySet<string>>(new Set());

  protected applyColumns(selected: ReadonlySet<string>) {
    this.shownColumnIds.set(selected);
    saveColumns(COLUMNS_KEY, selected);
  }

  protected toggleLists(set: FieldSet) {
    this.expanded.update((ids) => {
      const next = new Set(ids);
      if (!next.delete(set.id)) next.add(set.id);
      return next;
    });
  }
}

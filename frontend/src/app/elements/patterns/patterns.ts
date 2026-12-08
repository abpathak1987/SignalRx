import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { DeleteDialog } from '../../shared/delete-dialog';
import { Overview } from '../../shared/overview';
import { PageHeader } from '../../shared/page-header';
import { Popover } from '../../shared/popover';
import { SortHeader } from '../../shared/sort-header';
import { Timestamp } from '../../shared/timestamp';
import { Pattern, PatternsApi } from './patterns-api';

/** The overview of the workspace's patterns. */
@Component({
  selector: 'app-patterns',
  imports: [DeleteDialog, PageHeader, Popover, RouterLink, SortHeader, Timestamp],
  templateUrl: './patterns.html',
  styleUrl: '../../shared/overview.scss',
})
export class Patterns {
  private readonly api = inject(PatternsApi);

  protected readonly overview = new Overview<Pattern, 'name' | 'updatedAt' | 'description'>({
    load: () => this.api.getAll(),
    delete: (ids) => this.api.delete(ids),
    sort: { key: 'updatedAt', descending: true },
    sortValue: (pattern, key) => pattern[key] ?? '',
  });
}

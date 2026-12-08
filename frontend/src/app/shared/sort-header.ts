import { Component, computed, input } from '@angular/core';
import { Overview, OverviewItem } from './overview';

/** The heading of a column that the user can sort by. */
@Component({
  selector: 'th[appSortHeader]',
  template: `
    <button type="button" (click)="overview().sortBy(key())">
      <ng-content />
      <svg
        viewBox="0 0 24 24"
        aria-hidden="true"
        [class.current]="direction() !== 'none'"
        [class.ascending]="direction() === 'ascending'"
      >
        <path d="M12 5v14M7 14l5 5 5-5" />
      </svg>
    </button>
  `,
  styles: `
    button {
      display: inline-flex;
      align-items: center;
      gap: 0.25rem;
      padding: 0;
      font: inherit;
      color: inherit;
      background: none;
      border: 0;
      cursor: pointer;
    }
    svg {
      width: 1rem;
      fill: none;
      stroke: currentColor;
      stroke-width: 2;
      opacity: 0.35;
    }
    .current {
      opacity: 1;
    }
    .ascending {
      transform: rotate(180deg);
    }
  `,
  host: { '[attr.aria-sort]': 'direction()' },
})
export class SortHeader<Item extends OverviewItem, Key extends string> {
  readonly key = input.required<Key>({ alias: 'appSortHeader' });
  readonly overview = input.required<Overview<Item, Key>>();

  protected readonly direction = computed(() => {
    const { key, descending } = this.overview().sort();
    if (key !== this.key()) return 'none';
    return descending ? 'descending' : 'ascending';
  });
}

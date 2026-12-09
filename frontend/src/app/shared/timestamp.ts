import { DatePipe } from '@angular/common';
import { Component, computed, input } from '@angular/core';

/** A date with the time below it, for a table. */
@Component({
  selector: 'app-timestamp',
  imports: [DatePipe],
  template: `
    {{ value() | date: format() }}
    <small>{{ value() | date: 'h:mm a' }}</small>
  `,
  styles: `
    :host {
      white-space: nowrap;
    }
    small {
      display: block;
      font-size: 0.875rem;
      color: var(--color-text-muted);
    }
  `,
})
export class Timestamp {
  readonly value = input.required<string>();

  /** The year only matters for other years. */
  protected readonly format = computed(() =>
    new Date(this.value()).getFullYear() === new Date().getFullYear() ? 'MMM d' : 'MMM d, y',
  );
}

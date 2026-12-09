import { Component, computed, input } from '@angular/core';
import { Dialog } from './dialog';
import { Overview, OverviewItem } from './overview';

/** Asks whether to delete what the user chose in an overview. */
@Component({
  selector: 'app-delete-dialog',
  imports: [Dialog],
  template: `
    @if (overview().deleting()) {
      <app-dialog [heading]="heading()" (closed)="overview().deleting.set(null)">
        <p>This cannot be undone.</p>
        @if (overview().deleteError(); as message) {
          <p class="form-error" role="alert" data-testid="delete-error">{{ message }}</p>
        }
        <div class="dialog-actions">
          <button
            class="button button-secondary"
            type="button"
            (click)="overview().deleting.set(null)"
          >
            Cancel
          </button>
          <button
            class="button button-danger"
            type="button"
            data-testid="confirm-delete"
            [disabled]="overview().deleteBusy()"
            (click)="overview().delete()"
          >
            {{ overview().deleteBusy() ? 'Deleting…' : 'Delete' }}
          </button>
        </div>
      </app-dialog>
    }
  `,
})
export class DeleteDialog<Item extends OverviewItem, Key extends string> {
  readonly overview = input.required<Overview<Item, Key>>();
  /** What one item is called. The plural adds an "s". */
  readonly noun = input.required<string>();

  protected readonly heading = computed(() => {
    const items = this.overview().deleting() ?? [];
    return items.length === 1
      ? `Delete “${items[0].name}”?`
      : `Delete ${items.length} ${this.noun()}s?`;
  });
}

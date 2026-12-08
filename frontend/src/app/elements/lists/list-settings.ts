import { Component, input, output } from '@angular/core';
import { Dialog } from '../../shared/dialog';

/** What a list has besides its name, type and values. The page saves it together with those. */
@Component({
  selector: 'app-list-settings',
  imports: [Dialog],
  template: `
    <app-dialog heading="List settings" (closed)="closed.emit()">
      <form (submit)="$event.preventDefault(); applied.emit(text.value)">
        <div class="field">
          <label for="list-description">Description (optional)</label>
          <textarea
            #text
            id="list-description"
            rows="3"
            maxlength="500"
            data-testid="list-description"
            [value]="description()"
          ></textarea>
        </div>
        <div class="dialog-actions">
          <button class="button button-secondary" type="button" (click)="closed.emit()">
            Cancel
          </button>
          <button class="button" type="submit" data-testid="list-settings-apply">Apply</button>
        </div>
      </form>
    </app-dialog>
  `,
})
export class ListSettings {
  readonly description = input.required<string>();
  readonly applied = output<string>();
  readonly closed = output();
}

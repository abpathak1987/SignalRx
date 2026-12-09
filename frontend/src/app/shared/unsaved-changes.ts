import { Component, inject, input, signal } from '@angular/core';
import { CanDeactivateFn } from '@angular/router';
import { Auth } from '../auth/auth';
import { Dialog } from './dialog';

/** A page that may hold changes the user would lose by leaving it. */
export interface HasUnsavedChanges {
  canLeave(): boolean | Promise<boolean>;
}

export const unsavedChangesGuard: CanDeactivateFn<HasUnsavedChanges> = (page) => page.canLeave();

/** Asks the user before they leave a page with changes. Also needs `unsavedChangesGuard` on the route. */
@Component({
  selector: 'app-unsaved-changes',
  imports: [Dialog],
  template: `
    @if (answer()) {
      <app-dialog heading="Leave without saving?" (closed)="reply(false)">
        <p>Your changes to this {{ noun() }} will be lost.</p>
        <div class="dialog-actions">
          <button class="button button-secondary" type="button" (click)="reply(false)">
            Keep editing
          </button>
          <button
            class="button button-danger"
            type="button"
            data-testid="leave"
            (click)="reply(true)"
          >
            Leave
          </button>
        </div>
      </app-dialog>
    }
  `,
  host: { '(window:beforeunload)': 'warnBeforeUnload($event)' },
})
export class UnsavedChanges {
  private readonly auth = inject(Auth);

  readonly changed = input.required<boolean>();
  /** What the user is editing. */
  readonly noun = input.required<string>();

  /** Passes on the user's answer. Set while the dialog is open. */
  protected readonly answer = signal<((leave: boolean) => void) | null>(null);

  ask(): boolean | Promise<boolean> {
    // After logging out there is no way to save any more.
    if (!this.auth.user()) return true;
    this.answer()?.(false);
    return new Promise<boolean>((resolve) => this.answer.set(resolve));
  }

  protected reply(leave: boolean) {
    this.answer()?.(leave);
    this.answer.set(null);
  }

  protected warnBeforeUnload(event: Event) {
    if (this.changed()) event.preventDefault();
  }
}

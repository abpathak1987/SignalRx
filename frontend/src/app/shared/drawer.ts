import {
  Component,
  ElementRef,
  OnDestroy,
  afterNextRender,
  input,
  output,
  viewChild,
} from '@angular/core';

let nextId = 0;

/** A panel that slides over the page from the right. Show it with `@if`, and stop showing it when it emits `closed`. */
@Component({
  selector: 'app-drawer',
  template: `
    <dialog #dialog [attr.aria-labelledby]="id" (cancel)="cancel($event)">
      <div class="top">
        <h2 [id]="id">{{ heading() }}</h2>
        <button
          class="icon-button"
          type="button"
          aria-label="Close"
          title="Close"
          (click)="closed.emit()"
        >
          <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6 6l12 12M18 6 6 18" /></svg>
        </button>
      </div>
      <ng-content />
    </dialog>
  `,
  styles: `
    dialog {
      width: min(28rem, 100vw);
      max-width: none;
      height: 100dvh;
      max-height: none;
      padding: 0;
      margin: 0 0 0 auto;
      color: inherit;
      background: var(--color-surface);
      border: 0;
      box-shadow: 0 0 3rem rgb(0 0 0 / 25%);
    }
    dialog[open] {
      display: flex;
      flex-direction: column;
    }
    dialog::backdrop {
      background: rgb(0 0 0 / 40%);
    }
    .top {
      display: flex;
      align-items: center;
      gap: 1rem;
      padding: 1rem 1.25rem;
      border-bottom: var(--border-width) solid var(--color-border);
    }
    h2 {
      flex: 1;
      margin: 0;
      font-size: 1.25rem;
    }
    .icon-button {
      border-color: transparent;
    }
  `,
})
export class Drawer implements OnDestroy {
  readonly heading = input.required<string>();
  readonly closed = output();

  protected readonly id = `drawer-${nextId++}`;
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  constructor() {
    afterNextRender(() => this.dialog().nativeElement.showModal());
  }

  // Closing it, rather than only removing it, returns the focus to where it was.
  ngOnDestroy() {
    this.dialog().nativeElement.close();
  }

  /** The user pressed Escape. The page decides when the drawer goes. */
  protected cancel(event: Event) {
    event.preventDefault();
    this.closed.emit();
  }
}

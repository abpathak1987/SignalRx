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

/** A window over the page. Show it with `@if`, and stop showing it when it emits `closed`. */
@Component({
  selector: 'app-dialog',
  template: `
    <dialog #dialog [attr.aria-labelledby]="id" (cancel)="cancel($event)">
      <h2 [id]="id">{{ heading() }}</h2>
      <ng-content />
    </dialog>
  `,
  styles: `
    dialog {
      width: min(30rem, calc(100vw - 2rem));
      padding: 1.5rem;
      color: inherit;
      background: var(--color-surface);
      border: 0;
      border-radius: calc(var(--radius) * 2);
      box-shadow: 0 1rem 3rem rgb(0 0 0 / 25%);
    }
    dialog::backdrop {
      background: rgb(0 0 0 / 40%);
    }
    h2 {
      margin: 0 0 1rem;
      font-size: 1.25rem;
      overflow-wrap: anywhere;
    }
  `,
})
export class Dialog implements OnDestroy {
  readonly heading = input.required<string>();
  readonly closed = output();

  protected readonly id = `dialog-${nextId++}`;
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  constructor() {
    afterNextRender(() => this.dialog().nativeElement.showModal());
  }

  // Closing it, rather than only removing it, returns the focus to where it was.
  ngOnDestroy() {
    this.dialog().nativeElement.close();
  }

  /** The user pressed Escape. The page decides when the dialog goes. */
  protected cancel(event: Event) {
    event.preventDefault();
    this.closed.emit();
  }
}

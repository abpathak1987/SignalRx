import { Component, ElementRef, OnDestroy, input, output, viewChild } from '@angular/core';

let nextId = 0;

/**
 * A button that opens a small panel beside it. Content marked `trigger` goes in the button, the rest in the panel.
 * The browser shows the panel above everything else, and closes it on Escape or a click elsewhere.
 */
@Component({
  selector: 'app-popover',
  template: `
    <button
      #button
      type="button"
      class="icon-button"
      [attr.popovertarget]="id"
      [attr.aria-label]="label()"
      [title]="label()"
      [attr.data-testid]="testId()"
    >
      <ng-content select="[trigger]" />
    </button>
    <div #panel popover [id]="id" (beforetoggle)="beforeToggle($event)" (toggle)="fit($event)">
      <ng-content />
    </div>
  `,
  styles: `
    [popover] {
      position: fixed;
      inset: auto;
      max-height: calc(100vh - 1rem);
      padding: 0.5rem;
      margin: 0;
      overflow: auto;
      color: inherit;
      background: var(--color-surface);
      border: var(--border-width) solid var(--color-border);
      border-radius: var(--radius);
      box-shadow: 0 0.5rem 1.5rem rgb(0 0 0 / 15%);
    }
  `,
})
export class Popover implements OnDestroy {
  readonly label = input.required<string>();
  readonly testId = input<string>();
  readonly opened = output();

  protected readonly id = `popover-${nextId++}`;
  private readonly button = viewChild.required<ElementRef<HTMLElement>>('button');
  private readonly panel = viewChild.required<ElementRef<HTMLElement>>('panel');

  ngOnDestroy() {
    this.stopWatching();
  }

  close() {
    this.panel().nativeElement.hidePopover();
  }

  protected beforeToggle(event: ToggleEvent) {
    this.stopWatching();
    if (event.newState !== 'open') return;
    const button = this.button().nativeElement.getBoundingClientRect();
    const panel = this.panel().nativeElement;
    panel.style.top = `${button.bottom + 4}px`;
    panel.style.right = `${document.documentElement.clientWidth - button.right}px`;
    this.opened.emit();
    document.addEventListener('scroll', this.closeOnScroll, true);
  }

  /** Moves the panel up if it does not fit below the button. */
  protected fit(event: ToggleEvent) {
    if (event.newState !== 'open') return;
    const panel = this.panel().nativeElement;
    const { top, height } = panel.getBoundingClientRect();
    const lowest = window.innerHeight - height - 8;
    if (top > lowest) panel.style.top = `${Math.max(8, lowest)}px`;
  }

  // The panel does not move with the page, so it would lose its button.
  private readonly closeOnScroll = (event: Event) => {
    if (!this.panel().nativeElement.contains(event.target as Node)) this.close();
  };

  private stopWatching() {
    document.removeEventListener('scroll', this.closeOnScroll, true);
  }
}

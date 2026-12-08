import { Component, input } from '@angular/core';

/** The icon, heading and description at the top of a page. */
@Component({
  selector: 'app-page-header',
  template: `
    <svg viewBox="0 0 24 24" aria-hidden="true"><path [attr.d]="icon()" /></svg>
    <div>
      <h1>{{ heading() }}</h1>
      <p>{{ description() }}</p>
    </div>
  `,
  styles: `
    :host {
      display: flex;
      align-items: center;
      gap: 1rem;
      margin: 0.5rem 0 1.5rem;
    }
    svg {
      flex: none;
      width: 3rem;
      padding: 0.75rem;
      fill: none;
      stroke: var(--color-accent);
      stroke-width: 1.75;
      stroke-linecap: round;
      stroke-linejoin: round;
      background: color-mix(in srgb, var(--color-accent) 12%, transparent);
      border-radius: var(--radius);
    }
    h1,
    p {
      margin: 0;
    }
    h1 {
      font-size: 1.5rem;
      line-height: 1.3;
    }
    p {
      color: var(--color-text-muted);
    }
  `,
})
export class PageHeader {
  readonly heading = input.required<string>();
  readonly description = input.required<string>();
  /** The path data of a 24 by 24 outline icon. */
  readonly icon = input.required<string>();
}

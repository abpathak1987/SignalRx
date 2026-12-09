import { Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';

/** Says where a page is, below its section and the overview that Back leads to. */
@Component({
  selector: 'app-breadcrumbs',
  imports: [RouterLink],
  template: `
    <a class="back" [routerLink]="parentLink()" data-testid="back">
      <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M19 12H5M11 6l-6 6 6 6" /></svg>
      Back
    </a>
    <nav aria-label="Breadcrumb">
      <ol>
        <li>{{ section() }}</li>
        <li>
          <a [routerLink]="parentLink()">{{ parent() }}</a>
        </li>
        <li aria-current="page">{{ page() }}</li>
      </ol>
    </nav>
  `,
  styles: `
    :host {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 0.25rem 1.5rem;
      margin: 0.5rem 0 1rem;
    }
    .back {
      display: inline-flex;
      align-items: center;
      gap: 0.5rem;
      font-weight: 700;
      color: inherit;
      text-decoration: none;
    }
    svg {
      width: 1.25rem;
      fill: none;
      stroke: currentColor;
      stroke-width: 2;
      stroke-linecap: round;
      stroke-linejoin: round;
    }
    ol {
      display: flex;
      flex-wrap: wrap;
      padding: 0;
      margin: 0;
      list-style: none;
      color: var(--color-text-muted);
    }
    li + li::before {
      margin: 0 0.5rem;
      content: '/';
    }
    li a {
      color: inherit;
    }
  `,
})
export class Breadcrumbs {
  readonly section = input.required<string>();
  readonly parent = input.required<string>();
  readonly parentLink = input.required<string>();
  readonly page = input.required<string>();
}

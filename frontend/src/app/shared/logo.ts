import { Component } from '@angular/core';

@Component({
  selector: 'app-logo',
  template: `
    <svg viewBox="0 0 48 48" aria-hidden="true">
      <rect width="48" height="48" rx="11" fill="#1b2a4a" />
      <g fill="none" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round">
        <polyline points="9,26 13,20 17,29 21,22 25,25" stroke="#8fa0b8" />
        <line x1="25" y1="25" x2="33" y2="23" stroke="#2e7d5b" />
      </g>
      <circle cx="36" cy="23" r="3" fill="#2e7d5b" />
    </svg>
    <span>Signal <span class="accent">Rx</span></span>
  `,
  styles: `
    :host {
      --logo-height: 32px;
      display: inline-flex;
      align-items: center;
      gap: 0.3em;
      height: var(--logo-height);
      font-size: calc(var(--logo-height) * 0.62);
      font-weight: 700;
      line-height: 1;
      white-space: nowrap;
    }
    svg {
      height: 100%;
    }
    .accent {
      color: var(--color-accent);
    }
  `,
})
export class Logo {}

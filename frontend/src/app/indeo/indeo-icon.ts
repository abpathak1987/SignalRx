import { Component } from '@angular/core';

/** Indeo's mark: the pulse of the Signal Rx logo, ending in a spark. Takes its size from the font. */
@Component({
  selector: 'app-indeo-icon',
  template: `
    <svg viewBox="0 0 32 32" aria-hidden="true">
      <polyline class="pulse" pathLength="1" points="2,20 5.5,13 10,26 13.5,17 19.5,13.8" />
      <path
        class="spark"
        d="M21 3.5C21.9 10.6 23.4 12.1 30.5 13C23.4 13.9 21.9 15.4 21 22.5C20.1 15.4 18.6 13.9 11.5 13C18.6 12.1 20.1 10.6 21 3.5Z"
      />
    </svg>
  `,
  styles: `
    :host {
      display: inline-flex;
      flex: none;
    }
    svg {
      width: 1em;
      height: 1em;
      overflow: visible;
    }
    .pulse {
      fill: none;
      stroke: currentColor;
      stroke-width: 2.6;
      stroke-linecap: round;
      stroke-linejoin: round;
    }
    .spark {
      fill: var(--indeo-spark, var(--color-accent));
      stroke: var(--indeo-spark, var(--color-accent));
      stroke-width: 1.2;
      stroke-linejoin: round;
      transform-origin: 21px 13px;
    }

    /* While Indeo works, the pulse runs into the spark. */
    :host(.working) .pulse {
      stroke-dasharray: 1;
      animation: run 1.6s ease-in-out infinite;
    }
    :host(.working) .spark {
      animation: glow 1.6s ease-in-out infinite;
    }
    @keyframes run {
      from {
        stroke-dashoffset: 1;
      }
      50%,
      to {
        stroke-dashoffset: 0;
      }
    }
    @keyframes glow {
      from,
      40%,
      to {
        transform: scale(0.65);
      }
      65% {
        transform: scale(1.1) rotate(45deg);
      }
    }
    @media (prefers-reduced-motion: reduce) {
      :host(.working) .pulse,
      :host(.working) .spark {
        animation: none;
      }
    }
  `,
})
export class IndeoIcon {}

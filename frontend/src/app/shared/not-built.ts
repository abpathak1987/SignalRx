import { Component, input } from '@angular/core';
import { Route } from '@angular/router';

/** Stands in for a page that the navigation panel already links to. */
@Component({
  selector: 'app-not-built',
  template: `
    <h1>{{ heading() }}</h1>
    <p>This page is not built yet.</p>
  `,
})
export class NotBuilt {
  readonly heading = input.required<string>();
}

export function notBuilt(path: string, heading: string): Route {
  return { path, title: `${heading} | Signal Rx`, component: NotBuilt, data: { heading } };
}

import { Component, input, output } from '@angular/core';
import { PatternElement, dateFormats, example, randomCharacters } from './pattern-elements';

/** The settings of one element of a pattern. */
@Component({
  selector: 'app-element-fields',
  templateUrl: './element-fields.html',
  styles: `
    :host {
      display: flex;
      flex-wrap: wrap;
      gap: 0.75rem 1rem;
    }
    .field {
      flex: 0 1 16rem;
      margin-bottom: 0;
    }
    .short {
      flex-basis: 9rem;
    }
  `,
})
export class ElementFields {
  readonly element = input.required<PatternElement>();
  /** Makes the ids of the fields unique on the page. */
  readonly index = input.required<number>();
  readonly invalid = input(false);
  readonly changed = output<PatternElement>();

  protected readonly characters = randomCharacters;
  protected readonly formats = dateFormats.map((format) => ({
    value: format,
    label: `${format.toUpperCase()} (${example({ type: 'date', format })})`,
  }));

  /** A whole number that the API can read, or null if the field is empty. */
  protected number(event: Event) {
    const value = (event.target as HTMLInputElement).valueAsNumber;
    return Number.isNaN(value) ? null : Math.trunc(Math.min(Math.max(value, -1), 1_000_000_000));
  }
}

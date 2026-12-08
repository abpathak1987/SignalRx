import { formatDate } from '@angular/common';

export type RandomCharacters = 'lettersAndDigits' | 'letters' | 'digits';

/** One part of a tracking code. Numbers are null while their field is empty. */
export type PatternElement =
  | { type: 'constant'; value: string }
  | { type: 'variable'; name: string }
  | { type: 'autoNumber'; start: number | null; digits: number | null }
  | { type: 'date'; format: string }
  | { type: 'random'; length: number | null; characters: RandomCharacters };

export type ElementType = PatternElement['type'];

// The API enforces these too.
export const MAX_ELEMENTS = 20;
export const dateFormats = [
  'yyyyMMdd',
  'yyyy-MM-dd',
  'MMddyyyy',
  'ddMMyyyy',
  'yyMMdd',
  'yyyyMM',
  'yyyy',
];
export const delimiters = [
  { value: '', label: 'None' },
  { value: '-', label: 'Hyphen ( - )' },
  { value: '_', label: 'Underscore ( _ )' },
  { value: '.', label: 'Period ( . )' },
  { value: ':', label: 'Colon ( : )' },
  { value: '|', label: 'Pipe ( | )' },
  { value: '~', label: 'Tilde ( ~ )' },
];

export const elementTypes: { id: ElementType; label: string; help: string }[] = [
  { id: 'constant', label: 'Constant', help: 'The same text in every code.' },
  { id: 'variable', label: 'Variable', help: 'A value that comes from the submission.' },
  { id: 'autoNumber', label: 'Auto #', help: 'A number that goes up by one with every code.' },
  { id: 'date', label: 'Date', help: 'The date on which the code is made.' },
  { id: 'random', label: 'Random', help: 'Characters chosen at random for every code.' },
];

export const randomCharacters: { id: RandomCharacters; label: string }[] = [
  { id: 'lettersAndDigits', label: 'Letters and digits' },
  { id: 'letters', label: 'Letters' },
  { id: 'digits', label: 'Digits' },
];

// Fixed, so that the preview does not change with every key the user presses.
const samples: Record<RandomCharacters, string> = {
  lettersAndDigits: 'K7QX2MB9',
  letters: 'KTQXHMBW',
  digits: '47029318',
};

export function newElement(type: ElementType): PatternElement {
  switch (type) {
    case 'constant':
      return { type, value: '' };
    case 'variable':
      return { type, name: '' };
    case 'autoNumber':
      return { type, start: 1, digits: 5 };
    case 'date':
      return { type, format: dateFormats[0] };
    case 'random':
      return { type, length: 8, characters: 'lettersAndDigits' };
  }
}

/** What the element could look like in a code. Empty while it is not filled in. */
export function example(element: PatternElement, today = new Date()): string {
  switch (element.type) {
    case 'constant':
      return element.value.trim();
    case 'variable':
      return element.name.trim() && `{${element.name.trim()}}`;
    case 'autoNumber':
      return element.start === null
        ? ''
        : String(element.start).padStart(Math.min(element.digits ?? 1, 10), '0');
    case 'date':
      return formatDate(today, element.format, 'en-US');
    case 'random': {
      const length = Math.min(Math.max(element.length ?? 0, 0), 32);
      return samples[element.characters].repeat(4).slice(0, length);
    }
  }
}

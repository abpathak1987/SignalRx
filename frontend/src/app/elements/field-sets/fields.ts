import { dateFormats, delimiters } from '../patterns/pattern-elements';

export type FieldType = Field['type'];

/** One column of a dataset. Numbers are null while their input is empty. */
export type Field = {
  name: string;
  description: string | null;
  isRequired: boolean;
} & (
  | { type: 'text' }
  | { type: 'number' }
  | { type: 'date'; format: string }
  | { type: 'list'; listId: string | null; column: string | null }
  | { type: 'constant'; value: string }
  | { type: 'autoNumber'; start: number | null; digits: number | null }
  | { type: 'autofill'; patternId: string | null }
  | { type: 'concatenation'; fields: string[]; delimiter: string }
);

// The API enforces these too.
export const MAX_FIELDS = 200;
export { dateFormats, delimiters };

export const fieldTypes: { id: FieldType; label: string; help: string }[] = [
  { id: 'text', label: 'Text', help: 'Any text that people type.' },
  { id: 'number', label: 'Number', help: 'A number that people type.' },
  { id: 'date', label: 'Date', help: 'A date that people choose.' },
  { id: 'list', label: 'List', help: 'A value that people choose from a list.' },
  { id: 'constant', label: 'Constant', help: 'The same value in every row.' },
  { id: 'autoNumber', label: 'Auto number', help: 'A number that goes up by one with every row.' },
  { id: 'autofill', label: 'Autofill', help: 'A code that a pattern makes for every row.' },
  { id: 'concatenation', label: 'Concatenation', help: 'The values of other fields, joined.' },
];

export function typeLabel(type: FieldType) {
  return fieldTypes.find(({ id }) => id === type)!.label;
}

/** A field of another type, keeping what all types have. */
export function withType(field: Field, type: FieldType): Field {
  const { name, description, isRequired } = field;
  const common = { name, description, isRequired };
  if (field.type === type) return field;
  switch (type) {
    case 'text':
    case 'number':
      return { ...common, type };
    case 'date':
      return { ...common, type, format: dateFormats[0] };
    case 'list':
      return { ...common, type, listId: null, column: null };
    case 'constant':
      return { ...common, type, value: '' };
    case 'autoNumber':
      return { ...common, type, start: 1, digits: 5 };
    case 'autofill':
      return { ...common, type, patternId: null };
    case 'concatenation':
      return { ...common, type, fields: [], delimiter: '-' };
  }
}

export function newField(): Field {
  return { name: '', description: null, isRequired: false, type: 'text' };
}

const sameName = (a: string, b: string) => a.trim().toLowerCase() === b.trim().toLowerCase();

/** What stops the field from being saved, as far as the page can tell. The API checks the rest. */
export function findFieldError(field: Field, others: Field[]): string | null {
  const name = field.name.trim();
  if (!name) return 'Enter a name.';
  if (others.some((other) => sameName(other.name, name))) {
    return `Another field is called “${name}” too. Give every field a different name.`;
  }
  switch (field.type) {
    case 'list':
      return field.listId ? null : 'Choose a list.';
    case 'constant':
      return field.value.trim() ? null : 'Enter the value.';
    case 'autoNumber':
      return field.start === null || field.start < 0
        ? 'Start at a whole number from 0 to 999999999.'
        : field.digits === null || field.digits < 1 || field.digits > 10
          ? 'Use 1 to 10 digits.'
          : null;
    case 'autofill':
      return field.patternId ? null : 'Choose a pattern.';
    case 'concatenation':
      return field.fields.length < 2 ? 'Choose at least two fields to join.' : null;
    default:
      return null;
  }
}

/** Lets concatenations follow a field that was renamed. */
export function renameReferences(fields: Field[], from: string, to: string): Field[] {
  if (sameName(from, to)) return fields;
  return fields.map((field) =>
    field.type === 'concatenation' && field.fields.some((name) => sameName(name, from))
      ? { ...field, fields: field.fields.map((name) => (sameName(name, from) ? to.trim() : name)) }
      : field,
  );
}

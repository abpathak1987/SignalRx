import { ListType } from './lists-api';

// The API enforces these too.
export const MAX_COLUMNS = 10;
export const MAX_ROWS = 1000;

/** The values of a list while someone edits them. Rows may be shorter than the columns, or empty. */
export interface ListValues {
  columns: string[];
  rows: string[][];
}

export function columnLimits(type: ListType) {
  return type === 'dropdown' ? { min: 1, max: 1 } : { min: 2, max: MAX_COLUMNS };
}

const hasValue = (row: string[]) => row.some((value) => value.trim());

export function countRows({ rows }: ListValues) {
  return rows.filter(hasValue).length;
}

/** Counts the columns that have values. */
export function countColumns({ columns, rows }: ListValues) {
  return columns.filter((_, column) => rows.some((row) => row[column]?.trim())).length;
}

/**
 * Leaves out the empty rows and the unused columns at the end, which the grid offers for more values.
 * A column that the user has named stays. So do empty rows in between, so that row numbers in errors are right.
 */
export function withoutEmptyEnd({ columns, rows }: ListValues, type: ListType): ListValues {
  const isUnused = (column: number) =>
    /^Column \d+$/.test(columns[column]) && !rows.some((row) => row[column]?.trim());
  let width = columns.length;
  while (width > columnLimits(type).min && isUnused(width - 1)) width--;
  return {
    columns: columns.slice(0, width),
    rows: rows.slice(0, rows.findLastIndex(hasValue) + 1).map((row) => row.slice(0, width)),
  };
}

export function setValue(values: ListValues, row: number, column: number, value: string) {
  return paste(values, row, column, [[value]]);
}

export function addColumn({ columns, rows }: ListValues, at: number): ListValues {
  let number = columns.length + 1;
  while (columns.includes(`Column ${number}`)) number++;
  return {
    columns: columns.toSpliced(at, 0, `Column ${number}`),
    rows: rows.map((row) => columns.map((_, column) => row[column] ?? '').toSpliced(at, 0, '')),
  };
}

export function removeColumn({ columns, rows }: ListValues, at: number): ListValues {
  return { columns: columns.toSpliced(at, 1), rows: rows.map((row) => row.toSpliced(at, 1)) };
}

/** Gives the list the columns that its type needs. Never removes a column that has values. */
export function fitToType(values: ListValues, type: ListType): ListValues {
  const { min, max } = columnLimits(type);
  while (values.columns.length < min) values = addColumn(values, values.columns.length);
  for (let last = values.columns.length - 1; last >= max; last--) {
    if (!values.rows.some((row) => row[last]?.trim())) values = removeColumn(values, last);
  }
  return values;
}

/** Splits cells copied from a spreadsheet. */
export function parseCells(text: string) {
  return text
    .replace(/\r\n?/g, '\n')
    .replace(/\n$/, '')
    .split('\n')
    .map((line) => line.split('\t'));
}

/** Puts a block of cells into the rows, adding columns where it needs them. */
export function paste(values: ListValues, row: number, column: number, cells: string[][]) {
  const width = column + Math.max(...cells.map((line) => line.length));
  while (values.columns.length < width) values = addColumn(values, values.columns.length);
  const rows = [...values.rows];
  while (rows.length < row + cells.length) rows.push([]);
  cells.forEach((line, index) => {
    const current = rows[row + index];
    rows[row + index] = values.columns.map((_, i) => line[i - column] ?? current[i] ?? '');
  });
  return { columns: values.columns, rows };
}

import {
  addColumn,
  countColumns,
  countRows,
  fitToType,
  parseCells,
  paste,
  withoutEmptyEnd,
} from './list-values';

describe('list values', () => {
  it('reads cells copied from a spreadsheet', () => {
    expect(parseCells('Europe\tSpain\r\nAsia\t\r\n')).toEqual([
      ['Europe', 'Spain'],
      ['Asia', ''],
    ]);
  });

  it('pastes over values and adds the columns it needs', () => {
    const values = { columns: ['Region', 'Country'], rows: [['Europe', 'Spain']] };
    expect(paste(values, 1, 1, [['Japan', 'Tokyo'], ['India']])).toEqual({
      columns: ['Region', 'Country', 'Column 3'],
      rows: [
        ['Europe', 'Spain', ''],
        ['', 'Japan', 'Tokyo'],
        ['', 'India', ''],
      ],
    });
  });

  it('adds a column with an unused name between others', () => {
    const values = { columns: ['Column 1', 'Column 3'], rows: [['a', 'b'], ['c']] };
    expect(addColumn(values, 1)).toEqual({
      columns: ['Column 1', 'Column 4', 'Column 3'],
      rows: [
        ['a', '', 'b'],
        ['c', '', ''],
      ],
    });
  });

  it('fits the columns to the type without losing values', () => {
    const one = { columns: ['Column 1'], rows: [['a']] };
    const two = fitToType(one, 'dependent');
    expect(two.columns).toEqual(['Column 1', 'Column 2']);
    expect(fitToType(two, 'dropdown')).toEqual(one);
    const filled = paste(two, 0, 1, [['b']]);
    expect(fitToType(filled, 'dropdown')).toEqual(filled);
  });

  it('counts what has values', () => {
    const values = { columns: ['A', 'B'], rows: [['x', ' '], ['', ''], ['y'], [' ']] };
    expect(countRows(values)).toBe(2);
    expect(countColumns(values)).toBe(1);
  });

  it('leaves out unused rows and columns at the end', () => {
    const rows = [['x', '', '', ''], [], ['y', 'z', '', ''], ['', '', '', '']];
    const columns = ['Region', 'Country', 'Column 3', 'Column 4'];
    expect(withoutEmptyEnd({ columns, rows }, 'drillDown')).toEqual({
      columns: ['Region', 'Country'],
      rows: [['x', ''], [], ['y', 'z']],
    });
    const named = columns.with(2, 'City');
    expect(withoutEmptyEnd({ columns: named, rows }, 'drillDown').columns).toEqual(
      named.slice(0, 3),
    );
    const empty = { columns: ['Column 1', 'Column 2', 'Column 3'], rows: [] };
    expect(withoutEmptyEnd(empty, 'dependent').columns).toEqual(['Column 1', 'Column 2']);
  });
});

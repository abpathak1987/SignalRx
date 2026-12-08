import { dateFormats, example } from './pattern-elements';

describe('example', () => {
  const today = new Date(2026, 2, 9);

  it('shows what each kind of element adds to a code', () => {
    expect(example({ type: 'constant', value: ' SRX ' })).toBe('SRX');
    expect(example({ type: 'variable', name: 'Channel' })).toBe('{Channel}');
    expect(example({ type: 'autoNumber', start: 7, digits: 4 })).toBe('0007');
    expect(example({ type: 'autoNumber', start: 12345, digits: 4 })).toBe('12345');
    expect(example({ type: 'random', length: 10, characters: 'digits' })).toMatch(/^\d{10}$/);
    expect(dateFormats.map((format) => example({ type: 'date', format }, today))).toEqual([
      '20260309',
      '2026-03-09',
      '03092026',
      '09032026',
      '260309',
      '202603',
      '2026',
    ]);
  });

  it('is empty while the element is not filled in', () => {
    expect(example({ type: 'constant', value: ' ' })).toBe('');
    expect(example({ type: 'variable', name: '' })).toBe('');
    expect(example({ type: 'autoNumber', start: null, digits: 4 })).toBe('');
    expect(example({ type: 'random', length: null, characters: 'letters' })).toBe('');
  });
});

import { Field, findFieldError, renameReferences, withType } from './fields';

const text = (name: string): Field => ({
  name,
  description: null,
  isRequired: false,
  type: 'text',
});

describe('fields', () => {
  it('keeps the name, description and requirement when the type changes', () => {
    const field = { ...text('Start'), description: 'When', isRequired: true };
    expect(withType(field, 'date')).toEqual({ ...field, type: 'date', format: 'yyyyMMdd' });
    expect(withType(field, 'text')).toBe(field);
  });

  it('finds what the page can check before saving', () => {
    expect(findFieldError(text(' '), [])).toBe('Enter a name.');
    expect(findFieldError(text('campaign '), [text('Campaign')])).toContain('different name');
    expect(findFieldError(withType(text('Country'), 'list'), [])).toBe('Choose a list.');
    expect(findFieldError(withType(text('Code'), 'autofill'), [])).toBe('Choose a pattern.');
    expect(findFieldError(withType(text('Label'), 'concatenation'), [])).toContain('two fields');
    expect(findFieldError(text('Campaign'), [text('Budget')])).toBeNull();
  });

  it('lets concatenations follow a renamed field', () => {
    const label: Field = {
      ...text('Label'),
      type: 'concatenation',
      fields: ['Brand', 'Year'],
      delimiter: '-',
    };
    const [renamed, other] = renameReferences([label, text('Brand')], 'brand', 'Product ');
    expect(renamed).toMatchObject({ fields: ['Product', 'Year'] });
    expect(other).toEqual(text('Brand'));
  });
});

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { Auth } from '../../auth/auth';
import { FieldSetEditor } from './field-set-editor';
import { FieldOptions, FieldSetDetails } from './field-sets-api';

const options: FieldOptions = {
  lists: [
    { id: 'country', kind: 'standard', name: 'Country', columns: ['Country'] },
    { id: 'region', kind: 'powered', name: 'Region', columns: ['Region', 'Country'] },
  ],
  patterns: [{ id: 'web', name: 'Web code' }],
};

const saved: FieldSetDetails = {
  id: 'search',
  name: 'Paid search',
  description: null,
  createdBy: 'Ana',
  createdAt: '2026-03-02T10:00:00Z',
  updatedBy: 'Ana',
  updatedAt: '2026-03-02T10:00:00.1234567Z',
  fields: [
    { name: 'Campaign', description: null, isRequired: true, type: 'text' },
    { name: 'Brand', description: null, isRequired: false, type: 'text' },
    {
      name: 'Label',
      description: null,
      isRequired: false,
      type: 'concatenation',
      fields: ['Campaign', 'Brand'],
      delimiter: '_',
    },
  ],
};

describe('FieldSetEditor', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<FieldSetEditor>;
  let page: HTMLElement;

  const byTestId = <T extends HTMLElement>(id: string) =>
    page.querySelector<T>(`[data-testid=${id}]`)!;
  const rows = () => [...page.querySelectorAll<HTMLTableRowElement>('[data-testid=field-row]')];
  const rowText = () =>
    rows().map((row) =>
      [...row.cells]
        .map((cell) => cell.textContent!.replace(/\s+/g, ' ').trim())
        .filter((text) => text)
        .join(' '),
    );

  async function click(element: HTMLElement) {
    element.click();
    await fixture.whenStable();
  }

  async function type(selector: string, value: string) {
    const input = page.querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  }

  async function choose(selector: string, value: string) {
    const select = page.querySelector<HTMLSelectElement>(selector)!;
    select.value = value;
    select.dispatchEvent(new Event('change'));
    await fixture.whenStable();
  }

  async function open(id?: string) {
    fixture = TestBed.createComponent(FieldSetEditor);
    page = fixture.nativeElement;
    fixture.componentRef.setInput('id', id);
    await fixture.whenStable();
    http.expectOne('/api/field-sets/options').flush(options);
    if (id) http.expectOne(`/api/field-sets/${id}`).flush(saved);
    await fixture.whenStable();
  }

  beforeEach(() => {
    // Not available in the test environment.
    HTMLDialogElement.prototype.showModal ??= () => undefined;
    HTMLDialogElement.prototype.close ??= () => undefined;
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: Auth, useValue: { user: signal({ name: 'Ana' }) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('creates a field set from fields of several types', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    await open();
    expect(byTestId('fields-empty')).not.toBeNull();
    expect(byTestId<HTMLButtonElement>('field-set-save').disabled).toBe(true);
    await type('[data-testid=field-set-name]', 'Paid search');

    await click(byTestId('add-field'));
    await click(byTestId('field-apply'));
    expect(byTestId('field-error').textContent).toContain('Enter a name.');
    await type('#field-name', 'Region');
    await choose('#field-type', 'list');
    await choose('#field-list', 'region');
    await choose('#field-column', 'Country');
    await click(byTestId('field-apply'));

    await click(byTestId('add-field'));
    await type('#field-name', 'Code');
    await click(byTestId('field-required'));
    await choose('#field-type', 'autofill');
    await choose('#field-pattern', 'web');
    await click(byTestId('field-apply'));
    expect(rowText()).toEqual([
      '1 Region List Region, column Country',
      '2 Code Required Autofill Web code',
    ]);

    await click(byTestId('field-set-save'));
    const request = http.expectOne({ method: 'POST', url: '/api/field-sets' });
    expect(request.request.body).toEqual({
      name: 'Paid search',
      description: '',
      fields: [
        {
          name: 'Region',
          description: null,
          isRequired: false,
          type: 'list',
          listId: 'region',
          column: 'Country',
        },
        { name: 'Code', description: null, isRequired: true, type: 'autofill', patternId: 'web' },
      ],
    });
    request.flush(saved);
    await fixture.whenStable();
    expect(navigate).toHaveBeenCalledWith(['/app/elements/field-sets', 'search'], {
      replaceUrl: true,
    });
  });

  it('renames a field in the concatenations that use it, and moves fields', async () => {
    await open('search');
    await click(rows()[1].querySelector('button')!);
    await type('#field-name', 'Product');
    await click(byTestId('field-apply'));
    expect(rowText()[2]).toContain('Campaign, Product, with underscore');

    await click(rows()[1].querySelector<HTMLElement>('[title="Move up"]')!);
    expect(rowText()[0]).toContain('Product');
    await click(byTestId('field-set-save'));
    const request = http.expectOne({ method: 'PUT', url: '/api/field-sets/search' });
    expect(request.request.body.updatedAt).toBe(saved.updatedAt);
    expect(request.request.body.fields.map((field: { name: string }) => field.name)).toEqual([
      'Product',
      'Campaign',
      'Label',
    ]);
    request.flush(saved);
  });

  it('filters the fields, and shows the errors of hidden ones after saving', async () => {
    await open('search');
    await type('[data-testid=fields-search]', 'camp');
    expect(rows().length).toBe(1);
    expect(page.querySelector('[title="Move up"]')).toBeNull();
    await choose('[data-testid=fields-type]', 'concatenation');
    expect(byTestId('fields').closest('.table-card')!.textContent).toContain('No fields match');

    await type('[data-testid=field-set-name]', 'Changed');
    await click(byTestId('field-set-save'));
    http
      .expectOne({ method: 'PUT', url: '/api/field-sets/search' })
      .flush(
        { errors: { 'fields[1]': ['The list does not exist any more.'] } },
        { status: 400, statusText: 'Bad Request' },
      );
    await fixture.whenStable();
    expect(rows().length).toBe(3);
    expect(rows()[1].classList).toContain('invalid');
    expect(rows()[1].textContent).toContain('does not exist any more');
  });
});

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { Auth } from '../../auth/auth';
import { ListEditor } from './list-editor';
import { LIST_KIND, standardLists } from './list-kind';
import { ListDetails, ListsApi } from './lists-api';

const saved: ListDetails = {
  id: 'channel',
  name: 'Channel',
  description: null,
  type: 'dropdown',
  createdBy: 'Ana',
  createdAt: '2026-03-02T10:00:00Z',
  updatedBy: 'Ana',
  updatedAt: '2026-03-02T10:00:00.1234567Z',
  columns: ['Channel'],
  rows: [['Email'], ['Web']],
};

describe('ListEditor', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<ListEditor>;
  let page: HTMLElement;

  const byTestId = <T extends HTMLElement>(id: string) =>
    page.querySelector<T>(`[data-testid=${id}]`)!;
  const text = (id: string) => byTestId(id).textContent!.trim();
  const cell = (row: number, column = 0) =>
    page.querySelector<HTMLInputElement>(`[data-cell="cell-${row}-${column}"]`)!;
  const saveButton = () => byTestId<HTMLButtonElement>('list-save');

  async function type(input: HTMLInputElement, value: string) {
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  }

  async function pasteInto(input: HTMLInputElement, value: string) {
    const clipboardData = { getData: () => value };
    input.dispatchEvent(Object.assign(new Event('paste', { cancelable: true }), { clipboardData }));
    await fixture.whenStable();
  }

  async function save() {
    saveButton().click();
    await fixture.whenStable();
  }

  async function open(id?: string) {
    fixture = TestBed.createComponent(ListEditor);
    page = fixture.nativeElement;
    fixture.componentRef.setInput('id', id);
    await fixture.whenStable();
  }

  async function openSaved() {
    await open('channel');
    http.expectOne('/api/lists/channel').flush(saved);
    await fixture.whenStable();
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        ListsApi,
        { provide: LIST_KIND, useValue: standardLists },
        { provide: Auth, useValue: { user: signal({ name: 'Ana' }) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('creates a list and moves to its own address', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    await open();
    expect(text('list-status')).toBe('Never saved');
    expect(text('list-columns')).toBe('0 columns');
    expect(saveButton().disabled).toBe(true);

    await type(byTestId<HTMLInputElement>('list-name'), 'Channel');
    await pasteInto(cell(0), 'Email\nWeb\n');
    expect(text('list-columns')).toBe('1 column');
    expect(text('list-rows')).toBe('2 rows');
    await save();
    const request = http.expectOne({ method: 'POST', url: '/api/lists' });
    expect(request.request.body).toEqual({
      name: 'Channel',
      description: '',
      type: 'dropdown',
      columns: ['Column 1'],
      rows: [['Email'], ['Web']],
    });
    request.flush(saved);
    await fixture.whenStable();
    expect(navigate).toHaveBeenCalledWith(['/app/elements/lists', 'channel'], { replaceUrl: true });
    expect(fixture.componentInstance.canLeave()).toBe(true);
  });

  it('saves changes together with the version they are based on', async () => {
    await openSaved();
    expect(cell(1).value).toBe('Web');
    expect(saveButton().disabled).toBe(true);
    await type(cell(2), 'Print');
    expect(text('list-status')).toBe('Unsaved changes');
    await type(cell(2), '');
    expect(saveButton().disabled).toBe(true);
    await type(cell(2), 'Print');
    await save();
    const request = http.expectOne({ method: 'PUT', url: '/api/lists/channel' });
    expect(request.request.body.rows).toEqual([['Email'], ['Web'], ['Print']]);
    expect(request.request.body.updatedAt).toBe(saved.updatedAt);
    request.flush({ ...saved, rows: [['Email'], ['Web'], ['Print']] });
    await fixture.whenStable();
    expect(text('list-status')).toContain('Saved Mar 2, 2026');
  });

  it('shows which rows are wrong and keeps the values', async () => {
    await openSaved();
    await type(cell(2), 'email');
    await save();
    http
      .expectOne('/api/lists/channel')
      .flush(
        { errors: { 'rows[2]': ['Row 3 is the same as row 1.'], name: ['Enter a name.'] } },
        { status: 400, statusText: 'Bad Request' },
      );
    await fixture.whenStable();
    expect(text('list-error')).toBe('Row 3 is the same as row 1.');
    expect(page.querySelector('#list-name-error')!.textContent).toBe('Enter a name.');
    expect(cell(2).getAttribute('aria-invalid')).toBe('true');
    expect(cell(1).getAttribute('aria-invalid')).toBeNull();
    expect(cell(2).value).toBe('email');
  });

  it('refuses to paste several columns into a dropdown list', async () => {
    await open();
    await pasteInto(cell(0), 'Europe\tSpain');
    expect(text('list-paste-error')).toContain('Nothing was pasted');
    expect(text('list-rows')).toBe('0 rows');
  });

  it('has a column for each level in the other types', async () => {
    await open();
    const select = byTestId<HTMLSelectElement>('list-type');
    select.value = 'drillDown';
    select.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    await pasteInto(cell(0), 'Europe\tSpain\tMadrid');
    expect(text('list-columns')).toBe('3 columns');
  });

  it('asks before leaving with unsaved changes', async () => {
    await openSaved();
    expect(fixture.componentInstance.canLeave()).toBe(true);
    await type(cell(0), 'Mail');
    HTMLDialogElement.prototype.showModal ??= () => undefined; // not available in the test environment
    HTMLDialogElement.prototype.close ??= () => undefined;
    const answer = fixture.componentInstance.canLeave();
    await fixture.whenStable();
    byTestId('leave').click();
    expect(await answer).toBe(true);
  });

  it('says when the list does not exist', async () => {
    await open('gone');
    http.expectOne('/api/lists/gone').flush(null, { status: 404, statusText: 'Not Found' });
    await fixture.whenStable();
    expect(page.textContent).toContain('This list does not exist');
  });
});

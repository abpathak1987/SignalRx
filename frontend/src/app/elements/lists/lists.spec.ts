import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { LIST_KIND, ListKind, poweredLists, standardLists } from './list-kind';
import { Lists } from './lists';
import { List, ListType, ListsApi } from './lists-api';

function list(name: string, type: ListType, updatedAt: string, description = ''): List {
  const people = { createdBy: 'Ana', updatedBy: 'Ben' };
  return { id: name, name, description, type, createdAt: updatedAt, updatedAt, ...people };
}

describe('Lists', () => {
  let http: HttpTestingController;
  let kind: ListKind;
  let fixture: ComponentFixture<Lists>;
  let page: HTMLElement;

  const names = () =>
    [...page.querySelectorAll('td.name')].map((cell) => cell.firstChild!.textContent!.trim());
  const headers = () => [...page.querySelectorAll('th')].map((cell) => cell.textContent!.trim());

  async function click(text: string, scope = page) {
    const buttons = [...scope.querySelectorAll('button')];
    buttons.find((button) => button.textContent!.trim() === text)!.click();
    await fixture.whenStable();
  }

  async function search(text: string) {
    const input = page.querySelector<HTMLInputElement>('[type=search]')!;
    input.value = text;
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  }

  async function open(lists: List[]) {
    fixture = TestBed.createComponent(Lists);
    page = fixture.nativeElement;
    http.expectOne('/api/lists').flush(lists);
    await fixture.whenStable();
  }

  beforeEach(() => {
    localStorage.clear();
    kind = standardLists;
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        ListsApi,
        { provide: LIST_KIND, useFactory: () => kind },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  const three = [
    list('Channel', 'dropdown', '2026-03-02T10:00:00Z', 'Where it runs'),
    list('Brand', 'dependent', '2026-03-03T10:00:00Z'),
    list('Audience', 'dropdown', '2026-03-01T10:00:00Z'),
  ];

  it('shows the latest first and sorts by a column', async () => {
    await open(three);
    expect(names()).toEqual(['Brand', 'Channel', 'Audience']);
    await click('Name');
    expect(names()).toEqual(['Audience', 'Brand', 'Channel']);
    await click('Name');
    expect(names()).toEqual(['Channel', 'Brand', 'Audience']);
  });

  it('filters by type and by text in the name or description', async () => {
    await open(three);
    await click('Dropdown');
    expect(names()).toEqual(['Channel', 'Audience']);
    await search(' WHERE ');
    expect(names()).toEqual(['Channel']);
    expect(page.querySelector('[data-testid=lists-count]')!.textContent!.trim()).toBe('1 item');
    await search('nothing like this');
    expect(page.textContent).toContain('No lists match');
  });

  it('counts only visible rows as selected', async () => {
    await open(three);
    page.querySelector<HTMLInputElement>('[aria-label="Select all lists"]')!.click();
    await fixture.whenStable();
    expect(page.textContent).toContain('Delete 3 selected');
    await click('Dependent');
    expect(page.textContent).toContain('Delete 1 selected');
  });

  it('changes the columns on Apply and remembers them', async () => {
    await open(three);
    const picker = page.querySelector<HTMLElement>('app-column-picker')!;
    const panel = picker.querySelector<HTMLElement>('[popover]')!;
    panel.hidePopover = () => undefined; // not available in the test environment
    panel.dispatchEvent(Object.assign(new Event('beforetoggle'), { newState: 'open' }));
    await fixture.whenStable();

    const option = (text: string) =>
      [...picker.querySelectorAll('label')].find((label) => label.textContent!.trim() === text)!;
    const apply = [...picker.querySelectorAll('button')].find(
      (button) => button.textContent!.trim() === 'Apply',
    )!;
    expect(apply.disabled).toBe(true);
    expect(headers()).not.toContain('Created by');
    option('Created by').querySelector('input')!.click();
    option('Type').querySelector('input')!.click();
    await fixture.whenStable();
    expect(headers()).not.toContain('Created by');
    await click('Apply', picker);
    expect(headers()).toContain('Created by');
    expect(headers()).not.toContain('Type');

    fixture.destroy();
    await open(three);
    expect(headers()).toContain('Created by');
  });

  it('shows the lists of its own section', async () => {
    kind = poweredLists;
    fixture = TestBed.createComponent(Lists);
    page = fixture.nativeElement;
    http.expectOne('/api/powered-lists').flush([]);
    await fixture.whenStable();
    expect(page.querySelector('h1')!.textContent).toBe('Powered lists');
    expect(page.textContent).toContain('There are no powered lists yet.');
  });

  it('invites the user to create the first list', async () => {
    await open([]);
    expect(page.querySelector('[data-testid=lists-empty]')).not.toBeNull();
  });

  it('offers another try when loading fails', async () => {
    fixture = TestBed.createComponent(Lists);
    page = fixture.nativeElement;
    http.expectOne('/api/lists').flush(null, { status: 500, statusText: 'Error' });
    await fixture.whenStable();
    await click('Try again');
    http.expectOne('/api/lists').flush(three);
    await fixture.whenStable();
    expect(names()).toHaveLength(3);
  });
});

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from '../app.routes';
import { IndeoDraft, IndeoList } from './indeo';

const admin = { id: '1', name: 'Ana Ruiz', role: 'admin', workspaceName: 'Acme' };
const country: IndeoDraft<IndeoList> = {
  id: null,
  kind: 'standard',
  name: 'Country',
  description: null,
  type: 'dropdown',
  columns: ['Country'],
  rows: [['India'], ['Japan']],
  updatedAt: null,
};
const channel = {
  ...country,
  id: 'channel',
  name: 'Channel',
  columns: ['Channel'],
  rows: [['Email'], ['Web']],
  updatedAt: '2026-03-02T10:00:00Z',
};

const webCode = {
  id: 'web',
  name: 'Web code',
  description: null,
  elements: [{ type: 'constant', value: 'WEB' }],
  delimiter: '-',
  isUnlocked: false,
  requiresUniqueness: true,
  updatedAt: '2026-03-02T10:00:00Z',
};

describe('Indeo', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  const byTestId = <T extends HTMLElement>(id: string) =>
    harness.fixture.nativeElement.querySelector(`[data-testid="${id}"]`) as T;
  const value = (id: string) => byTestId<HTMLInputElement>(id).value;
  const cell = (row: number) =>
    harness.fixture.nativeElement.querySelector(`[data-cell="cell-${row}-0"]`) as HTMLInputElement;

  async function type(id: string, text: string) {
    const input = byTestId<HTMLInputElement>(id);
    input.value = text;
    input.dispatchEvent(new Event('input'));
    await harness.fixture.whenStable();
  }

  async function click(id: string) {
    byTestId(id).click();
    await harness.fixture.whenStable();
  }

  async function open(url: string, { role = 'admin', isEnabled = true, isConnected = true } = {}) {
    const navigation = harness.navigateByUrl(url);
    await vi.waitFor(() => http.expectOne('/api/auth/me').flush({ ...admin, role }));
    await navigation;
    if (role === 'admin') http.expectOne('/api/indeo').flush({ isEnabled, isConnected });
    await harness.fixture.whenStable();
  }

  async function openChannel() {
    await open('/app/elements/lists/channel');
    http.expectOne('/api/lists/channel').flush(channel);
    await harness.fixture.whenStable();
  }

  async function ask(question: string) {
    if (!byTestId('indeo-panel')) await click('indeo-toggle');
    await type('indeo-question', question);
    await click('indeo-send');
    return http.expectOne({ method: 'POST', url: '/api/indeo' });
  }

  beforeEach(async () => {
    vi.stubGlobal('innerWidth', 1400);
    // Not available in the test environment.
    HTMLDialogElement.prototype.showModal ??= () => undefined;
    HTMLDialogElement.prototype.close ??= () => undefined;
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter(routes, withComponentInputBinding()),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    http.verify();
  });

  it('is there only for admins of a client that has it', async () => {
    await open('/app', { isEnabled: false });
    expect(byTestId('indeo-toggle')).toBeNull();
  });

  it('is not there for members', async () => {
    await open('/app', { role: 'member' });
    expect(byTestId('indeo-toggle')).toBeNull();
  });

  it('says when the server has no key', async () => {
    await open('/app', { isConnected: false });
    await click('indeo-toggle');
    expect(byTestId('indeo-not-connected')).not.toBeNull();
    expect(byTestId('indeo-question')).toBeNull();
  });

  it('fills in a new list on its page, without saving it', async () => {
    await open('/app');
    const request = await ask('Add a list named Country');
    expect(request.request.body).toEqual({
      question: 'Add a list named Country',
      earlier: [],
      openList: null,
      openPattern: null,
      openFieldSet: null,
    });
    expect(byTestId<HTMLButtonElement>('indeo-send').disabled).toBe(true);
    request.flush({ answer: 'Here is Country.', list: country, isNew: true });

    await vi.waitFor(() => expect(TestBed.inject(Router).url).toBe('/app/elements/lists/create'));
    await harness.fixture.whenStable();
    expect(value('list-name')).toBe('Country');
    expect(cell(1).value).toBe('Japan');
    expect(byTestId('list-status').textContent).toContain('Never saved');
    expect(byTestId<HTMLButtonElement>('list-save').disabled).toBe(false);
    expect(byTestId('indeo-log').textContent).toContain('Here is Country.');
    expect(byTestId('indeo-draft').textContent).toContain('2 rows');
  });

  it('asks before a draft replaces unsaved changes, and keeps it for later', async () => {
    await open('/app/elements/lists/create');
    await type('list-name', 'Mine');
    (await ask('Add Country')).flush({ answer: 'Done.', list: country, isNew: true });
    await harness.fixture.whenStable();
    byTestId('leave').closest('div')!.querySelector('button')!.click(); // Keep editing
    await harness.fixture.whenStable();
    expect(value('list-name')).toBe('Mine');

    await click('indeo-open-draft');
    await click('leave');
    await harness.fixture.whenStable();
    expect(value('list-name')).toBe('Country');
    expect(byTestId('indeo-open-draft')).toBeNull();
  });

  it('changes the open list, including what is not saved yet', async () => {
    await openChannel();
    await type('list-name', 'Channels');
    const request = await ask('Add Print');
    const { openList } = request.request.body;
    expect(openList).toMatchObject({ id: 'channel', kind: 'standard', name: 'Channels' });
    const draft = { ...openList, rows: [...openList.rows, ['Print']], updatedAt: null };
    request.flush({ answer: 'Added.', list: draft, isNew: false });
    await harness.fixture.whenStable();
    expect(cell(2).value).toBe('Print');

    await click('list-save');
    const save = http.expectOne({ method: 'PUT', url: '/api/lists/channel' });
    expect(save.request.body).toMatchObject({
      name: 'Channels',
      rows: [['Email'], ['Web'], ['Print']],
      updatedAt: channel.updatedAt,
    });
    save.flush(channel);
  });

  it('does not overwrite what the user typed while it worked', async () => {
    await openChannel();
    const request = await ask('Add Print');
    await type('list-name', 'Typed meanwhile');
    const draft = { ...channel, rows: [['Print']], updatedAt: null };
    request.flush({ answer: 'Added.', list: draft, isNew: false });
    await harness.fixture.whenStable();
    expect(value('list-name')).toBe('Typed meanwhile');
    expect(cell(0).value).toBe('Email');
    expect(byTestId('indeo-draft').textContent).toContain('Not filled in');
  });

  it('opens another saved list with its changes, based on the version it read', async () => {
    await openChannel();
    const draft = { ...channel, id: 'region', name: 'Region', rows: [['North'], ['South']] };
    (await ask('Add South to Region')).flush({ answer: 'Added.', list: draft, isNew: false });
    await vi.waitFor(() =>
      http
        .expectOne('/api/lists/region')
        .flush({ ...draft, rows: [['North']], updatedAt: '2026-04-01T10:00:00Z' }),
    );
    await harness.fixture.whenStable();
    expect(value('list-name')).toBe('Region');
    expect(cell(1).value).toBe('South');

    await click('list-save');
    const save = http.expectOne({ method: 'PUT', url: '/api/lists/region' });
    expect(save.request.body.updatedAt).toBe(draft.updatedAt);
    save.flush({ ...draft });
  });

  it('fills in a new pattern on its page, also from a list', async () => {
    await openChannel();
    const pattern = { ...webCode, id: null, updatedAt: null };
    (await ask('Make a web code')).flush({ answer: 'Here.', list: null, pattern, isNew: true });
    await vi.waitFor(() =>
      expect(TestBed.inject(Router).url).toBe('/app/elements/patterns/create'),
    );
    await harness.fixture.whenStable();
    expect(value('pattern-name')).toBe('Web code');
    expect(byTestId('pattern-preview').textContent).toContain('WEB');
    expect(byTestId('indeo-draft').textContent).toContain('1 element');

    await click('pattern-save');
    const save = http.expectOne({ method: 'POST', url: '/api/patterns' });
    expect(save.request.body).toMatchObject({ elements: webCode.elements, delimiter: '-' });
    save.flush({ title: 'Taken' }, { status: 409, statusText: 'Conflict' });
  });

  it('changes the open pattern', async () => {
    await open('/app/elements/patterns/web');
    http.expectOne('/api/patterns/web').flush(webCode);
    await harness.fixture.whenStable();
    const request = await ask('Use an underscore');
    const { openList, openPattern } = request.request.body;
    expect(openList).toBeNull();
    expect(openPattern).toMatchObject({ id: 'web', elements: webCode.elements });
    const pattern = { ...webCode, delimiter: '_', updatedAt: null };
    request.flush({ answer: 'Changed.', list: null, pattern, isNew: false });
    await harness.fixture.whenStable();
    expect(value('pattern-delimiter')).toBe('_');

    await click('pattern-save');
    const save = http.expectOne({ method: 'PUT', url: '/api/patterns/web' });
    expect(save.request.body).toMatchObject({ delimiter: '_', updatedAt: webCode.updatedAt });
    save.flush({ ...webCode, delimiter: '_' });
  });

  it('fills in a new field set on its page', async () => {
    await open('/app');
    const fieldSet = {
      id: null,
      name: 'Paid search',
      description: null,
      fields: [{ name: 'Campaign', description: null, isRequired: true, type: 'text' }],
      updatedAt: null,
    };
    (await ask('Make a field set')).flush({
      answer: 'Here.',
      list: null,
      pattern: null,
      fieldSet,
      isNew: true,
    });
    await vi.waitFor(() =>
      expect(TestBed.inject(Router).url).toBe('/app/elements/field-sets/create'),
    );
    await vi.waitFor(() =>
      http.expectOne('/api/field-sets/options').flush({ lists: [], patterns: [] }),
    );
    await harness.fixture.whenStable();
    // Once it is filled in, the page checks for lists and patterns that are new.
    http.expectOne('/api/field-sets/options').flush({ lists: [], patterns: [] });
    expect(value('field-set-name')).toBe('Paid search');
    expect(byTestId('fields').textContent).toContain('Campaign');
    expect(byTestId('indeo-draft').textContent).toContain('1 field');
  });

  it('shows why it cannot answer, tries again and remembers the conversation', async () => {
    await open('/app');
    (await ask('Hello')).flush(
      { title: 'Indeo is busy.' },
      { status: 503, statusText: 'Service Unavailable' },
    );
    await harness.fixture.whenStable();
    expect(byTestId('indeo-error').textContent).toContain('Indeo is busy.');

    byTestId('indeo-error').querySelector('button')!.click();
    const again = http.expectOne({ method: 'POST', url: '/api/indeo' });
    expect(again.request.body).toMatchObject({ question: 'Hello', earlier: [] });
    again.flush({ answer: 'Hi.', list: null, isNew: false });
    await harness.fixture.whenStable();
    expect(byTestId('indeo-error')).toBeNull();

    const next = await ask('And now?');
    expect(next.request.body.earlier).toEqual([{ question: 'Hello', answer: 'Hi.' }]);
    await click('indeo-clear');
    expect(next.cancelled).toBe(true);
    expect(byTestId('indeo-log').textContent).not.toContain('And now?');
  });

  it('forgets the conversation when the user logs out', async () => {
    await open('/app');
    const request = await ask('Something private');
    await click('logout');
    http.expectOne('/api/auth/logout').flush(null);
    await vi.waitFor(() => http.expectOne('/api/auth/client').flush(null));
    expect(request.cancelled).toBe(true);
    await open('/app');
    expect(byTestId('indeo-panel')).toBeNull();
    await click('indeo-toggle');
    expect(byTestId('indeo-log').textContent).not.toContain('private');
  });
});

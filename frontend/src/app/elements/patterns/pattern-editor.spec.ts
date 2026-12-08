import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { PatternEditor } from './pattern-editor';
import { PatternDetails } from './patterns-api';

const saved: PatternDetails = {
  id: 'web',
  name: 'Web code',
  description: null,
  updatedAt: '2026-03-02T10:00:00.1234567Z',
  elements: [
    { type: 'constant', value: 'SRX' },
    { type: 'variable', name: 'Channel' },
  ],
  delimiter: '_',
  isUnlocked: false,
  requiresUniqueness: true,
};

describe('PatternEditor', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<PatternEditor>;
  let page: HTMLElement;

  const byTestId = <T extends HTMLElement>(id: string) =>
    page.querySelector<T>(`[data-testid=${id}]`)!;
  const saveButton = () => byTestId<HTMLButtonElement>('pattern-save');
  const preview = () => byTestId('pattern-preview').textContent!.replace(/\s/g, '');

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

  async function open(id?: string) {
    fixture = TestBed.createComponent(PatternEditor);
    page = fixture.nativeElement;
    fixture.componentRef.setInput('id', id);
    await fixture.whenStable();
    if (id) http.expectOne(`/api/patterns/${id}`).flush(saved);
    await fixture.whenStable();
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('creates a pattern and moves to its own address', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    await open();
    expect(saveButton().disabled).toBe(true);
    await type('#pattern-name', 'Web code');
    await click(byTestId('add-constant'));
    await type('#element-0', 'SRX');
    await click(byTestId('add-autoNumber'));
    await type('#element-1-digits', '3');
    expect(preview()).toBe('SRX001');

    await click(saveButton());
    const request = http.expectOne({ method: 'POST', url: '/api/patterns' });
    expect(request.request.body).toEqual({
      name: 'Web code',
      description: '',
      elements: [
        { type: 'constant', value: 'SRX' },
        { type: 'autoNumber', start: 1, digits: 3 },
      ],
      delimiter: '',
      isUnlocked: false,
      requiresUniqueness: false,
    });
    request.flush(saved);
    await fixture.whenStable();
    expect(navigate).toHaveBeenCalledWith(['/app/elements/patterns', 'web'], { replaceUrl: true });
    expect(fixture.componentInstance.canLeave()).toBe(true);
  });

  it('moves and removes elements', async () => {
    await open('web');
    expect(preview()).toBe('SRX_{Channel}');
    await click(page.querySelector('[aria-label="Move down: Constant, element 1"]')!);
    expect(preview()).toBe('{Channel}_SRX');
    expect(saveButton().disabled).toBe(false);
    await click(page.querySelector('[aria-label="Move up: Constant, element 2"]')!);
    expect(saveButton().disabled).toBe(true);
    await click(page.querySelector('[aria-label="Remove: Constant, element 1"]')!);
    expect(preview()).toBe('{Channel}');

    await click(saveButton());
    const { request } = http.expectOne({ method: 'PUT', url: '/api/patterns/web' });
    expect(request.body.elements).toEqual([{ type: 'variable', name: 'Channel' }]);
    expect(request.body.updatedAt).toBe(saved.updatedAt);
  });

  it('shows errors at the element they belong to', async () => {
    await open('web');
    await type('#element-1', '');
    await click(saveButton());
    http.expectOne('/api/patterns/web').flush(
      {
        errors: {
          'elements[1]': ['Enter the name of the variable.'],
          delimiter: ['Choose one of the delimiters.'],
        },
      },
      { status: 400, statusText: 'Bad Request' },
    );
    await fixture.whenStable();
    expect(page.querySelector('#element-1-error')!.textContent!.trim()).toBe(
      'Enter the name of the variable.',
    );
    expect(page.querySelector('#element-1')!.getAttribute('aria-invalid')).toBe('true');
    expect(page.querySelector('#element-0')!.getAttribute('aria-invalid')).toBe('false');
    expect(byTestId('pattern-error').textContent!.trim()).toBe('Choose one of the delimiters.');
  });
});

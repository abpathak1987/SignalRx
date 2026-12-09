import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { FieldSet } from './field-sets-api';
import { FieldSets } from './field-sets';

const set = (name: string, lists: number): FieldSet => ({
  id: name,
  name,
  description: null,
  createdBy: 'Ana',
  createdAt: '2026-03-02T10:00:00Z',
  updatedBy: 'Ana',
  updatedAt: '2026-03-02T10:00:00Z',
  fieldCount: lists,
  lists: Array.from({ length: lists }, (_, index) => ({
    id: `l${index}`,
    kind: index ? 'standard' : 'powered',
    name: `List ${index + 1}`,
  })),
});

describe('FieldSets', () => {
  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
  });

  it('shows the lists that each field set uses, a few at first', async () => {
    const fixture = TestBed.createComponent(FieldSets);
    TestBed.inject(HttpTestingController)
      .expectOne('/api/field-sets')
      .flush([set('Search', 6), set('Empty', 0)]);
    await fixture.whenStable();
    const [search, empty] = [
      ...fixture.nativeElement.querySelectorAll('[data-testid=field-set-lists]'),
    ] as HTMLElement[];

    expect(search.querySelectorAll('a').length).toBe(4);
    expect(search.querySelector('a')!.getAttribute('href')).toBe('/app/elements/powered-lists/l0');
    expect(empty.textContent!.trim()).toBe('–');
    search.querySelector('button')!.click();
    await fixture.whenStable();
    expect(search.querySelectorAll('a').length).toBe(6);
    expect(search.querySelector('button')!.textContent).toContain('Show less');
  });
});

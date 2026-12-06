import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { App } from './app';

describe('App', () => {
  let http: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('shows the API as connected when it is ready', async () => {
    const fixture = TestBed.createComponent(App);
    http.expectOne('/health/ready').flush('Healthy');
    await fixture.whenStable();

    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector('h1')?.textContent).toContain('SignalRx');
    expect(element.textContent).toContain('connected');
  });

  it('shows the API as unavailable when the check fails', async () => {
    const fixture = TestBed.createComponent(App);
    http
      .expectOne('/health/ready')
      .flush('Unhealthy', { status: 503, statusText: 'Service Unavailable' });
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain('unavailable');
  });
});

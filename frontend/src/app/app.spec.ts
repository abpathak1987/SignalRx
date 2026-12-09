import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from './app.routes';
import { Client, InvitationDetails, User, sessionExpiredInterceptor } from './auth/auth';

const user: User = {
  id: '1',
  name: 'Ana Ruiz',
  email: 'ana@example.com',
  role: 'member',
  workspaceId: '2',
  workspaceName: 'Acme',
  workspaceIconUrl: null,
};

describe('signing in', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  const page = () => harness.routeNativeElement!;
  const byTestId = <T extends HTMLElement>(id: string) =>
    page().querySelector<T>(`[data-testid="${id}"]`);

  function type(id: string, value: string) {
    const input = byTestId<HTMLInputElement>(id)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  async function openLogin(demo: object | null = null) {
    await harness.navigateByUrl('/login/email');
    const request = http.expectOne('/api/demo');
    if (demo) request.flush(demo);
    else request.flush(null, { status: 404, statusText: 'Not Found' });
    await harness.fixture.whenStable();
  }

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([sessionExpiredInterceptor])),
        provideHttpClientTesting(),
        provideRouter(routes),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => http.verify());

  async function openWelcome(client: Client | null, url = '/login') {
    await harness.navigateByUrl(url);
    const request = http.expectOne('/api/auth/client');
    if (client) request.flush(client);
    else request.flush(null, { status: 404, statusText: 'Not Found' });
    await harness.fixture.whenStable();
  }

  it('offers single sign-on at a client that has it', async () => {
    await openWelcome({ name: 'Acme', logoUrl: null, hasSso: true });
    expect(byTestId('login-sso')!.textContent).toContain('Log in at Acme');
    expect(byTestId('login-sso')!.getAttribute('href')).toBe('/api/auth/sso');
    expect(byTestId('login-sso-error')).toBeNull();
  });

  it('offers only the Signal Rx login elsewhere', async () => {
    await openWelcome({ name: 'Acme', logoUrl: null, hasSso: false });
    expect(byTestId('login-sso')).toBeNull();
    await openInvite(null);
    await openWelcome(null);
    expect(byTestId('login-sso')).toBeNull();
    expect(byTestId('login-signalrx')!.getAttribute('href')).toBe('/login/email');
  });

  it('says when single sign-on failed', async () => {
    await openWelcome({ name: 'Acme', logoUrl: null, hasSso: true }, '/login?error=sso');
    expect(byTestId('login-sso-error')).not.toBeNull();
  });

  it('logs in and opens the app', async () => {
    await openLogin();
    type('login-email', user.email);
    type('login-password', 'secret-password');
    byTestId('login-submit')!.click();
    await harness.fixture.whenStable();
    expect(byTestId<HTMLButtonElement>('login-submit')!.disabled).toBe(true);

    const request = http.expectOne('/api/auth/login');
    expect(request.request.body).toEqual({ email: user.email, password: 'secret-password' });
    request.flush(user);
    await harness.fixture.whenStable();

    expect(TestBed.inject(Router).url).toBe('/app');
    expect(harness.fixture.nativeElement.textContent).toContain(user.workspaceName);
  });

  it('shows why a login was refused and allows another try', async () => {
    await openLogin();
    expect(byTestId('login-error')).toBeNull();
    byTestId('login-submit')!.click();
    http
      .expectOne('/api/auth/login')
      .flush({ title: 'Incorrect.' }, { status: 401, statusText: 'Unauthorized' });
    await harness.fixture.whenStable();

    expect(byTestId('login-error')!.textContent).toContain('Incorrect.');
    expect(byTestId<HTMLButtonElement>('login-submit')!.disabled).toBe(false);
  });

  it('offers the demo login only when the server does', async () => {
    await openLogin();
    expect(page().textContent).not.toContain('demo account');
    await openInvite(null);
    await openLogin({ email: 'demo@example.com', password: 'pw' });
    expect(page().textContent).toContain('demo account');
  });

  async function openInvite(invitation: InvitationDetails | null) {
    await harness.navigateByUrl('/invite#token-1');
    const request = http.expectOne('/api/auth/invitation');
    expect(request.request.body).toEqual({ token: 'token-1' });
    if (invitation) request.flush(invitation);
    else request.flush(null, { status: 404, statusText: 'Not Found' });
    await harness.fixture.whenStable();
  }

  it('creates an account from an invitation and shows errors beside their fields', async () => {
    await openInvite({ workspaceName: 'Acme', email: user.email, hasSso: false });
    expect(page().textContent).toContain('You are invited to Acme');
    expect(byTestId('signup-sso')).toBeNull();
    type('signup-name', user.name);
    byTestId('signup-submit')!.click();

    const request = http.expectOne('/api/auth/signup');
    expect(request.request.body).toEqual({ token: 'token-1', name: user.name, password: '' });
    request.flush(
      { title: 'Invalid', errors: { password: ['Choose a password.'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    await harness.fixture.whenStable();

    expect(page().querySelector('#password-error')!.textContent).toBe('Choose a password.');
    expect(byTestId('signup-error')).toBeNull();
  });

  it('passes the invitation on to the company login', async () => {
    await openInvite({ workspaceName: 'Acme', email: user.email, hasSso: true });
    const form = byTestId('signup-sso')!.closest('form')!;
    expect(form.getAttribute('action')).toBe('/api/auth/sso');
    expect(form.method).toBe('post');
    expect(form.querySelector<HTMLInputElement>('[name=token]')!.value).toBe('token-1');
  });

  it('says when an invitation is not valid', async () => {
    await openInvite(null);
    expect(byTestId('invite-invalid')).not.toBeNull();
    expect(byTestId('signup-submit')).toBeNull();
  });

  it('keeps members out of the admin pages', async () => {
    await harness.navigateByUrl('/login');
    http.expectOne('/api/auth/client').flush({ name: 'Acme', logoUrl: null, hasSso: false });
    const navigation = harness.navigateByUrl('/app/organizations/users');
    await vi.waitFor(() => http.expectOne('/api/auth/me').flush(user));
    await navigation;
    expect(TestBed.inject(Router).url).toBe('/app');
    expect(byTestId('nav-organizations')).toBeNull();
  });
});

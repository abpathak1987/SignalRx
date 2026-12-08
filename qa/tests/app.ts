import { test as base, expect, request, type Page } from '@playwright/test';

export { expect };

export const demo = { email: 'demo@example.com', password: 'Demo-Passw0rd!' };
export const contosoAdmin = { email: 'admin@contoso.example', password: demo.password };

/** Like Playwright's `test`, but also fails on uncaught page errors and 5xx responses. */
export const test = base.extend({
  page: async ({ page }, use) => {
    const problems: string[] = [];
    page.on('pageerror', (error) => problems.push(`page error: ${error.message}`));
    page.on('response', (response) => {
      if (response.status() >= 500) problems.push(`${response.status()} from ${response.url()}`);
    });
    await use(page);
    expect(problems, 'the app raised errors during the test').toEqual([]);
  },
});

export function newUser() {
  const id = `${Date.now()}-${Math.random().toString(36).slice(2, 8)}`;
  return { name: 'Quinn Tester', email: `qa-${id}@example.com`, password: 'Quinn-Passw0rd!' };
}

/** Invites someone as an admin would, and returns the path of their link. */
export async function invite(admin: typeof demo, email: string, role = 'member') {
  const api = await request.newContext({ baseURL: process.env.BASE_URL });
  expect((await api.post('/api/auth/login', { data: admin })).status()).toBe(200);
  const response = await api.post('/api/people/invitations', { data: { email, role } });
  const body = await response.json();
  await api.dispose();
  return { status: response.status(), path: `/invite#${body.token}` };
}

/** Signs up a new member of Contoso Health, which keeps the demo login's workspace clean. */
export async function signUp(page: Page, user: ReturnType<typeof newUser>) {
  const { path } = await invite(contosoAdmin, user.email);
  await page.goto(path);
  await acceptInvitation(page, user);
}

export async function acceptInvitation(page: Page, user: ReturnType<typeof newUser>) {
  await page.getByTestId('signup-name').fill(user.name);
  await page.getByTestId('signup-password').fill(user.password);
  await page.getByTestId('signup-submit').click();
}

export async function logIn(page: Page, user: { email: string; password: string }) {
  await page.goto('/login/email');
  await page.getByTestId('login-email').fill(user.email);
  await page.getByTestId('login-password').fill(user.password);
  await page.getByTestId('login-submit').click();
}

export async function openUsers(page: Page) {
  await page.getByTestId('nav-organizations').click();
  await page.getByTestId('nav-organizations-users').click();
}

export async function expectSignedIn(page: Page) {
  await expect(page).toHaveURL(/\/app(\/|\?|$)/);
  await expect(page.getByTestId('app-shell')).toBeVisible();
}

export async function expectAtLogin(page: Page) {
  await expect(page).toHaveURL(/\/login(\?|$)/);
  await expect(page.getByTestId('login-signalrx')).toBeVisible();
  await expect(page.getByTestId('app-shell')).toHaveCount(0);
}

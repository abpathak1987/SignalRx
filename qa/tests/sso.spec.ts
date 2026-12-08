// Ships with the kit. Logs in through the local identity provider in dev/idp.yaml.
import type { Page } from '@playwright/test';
import { demo, expect, expectAtLogin, expectSignedIn, invite, test } from './app';

async function enterCompanyPassword(page: Page, email: string) {
  await expect(page).toHaveURL(/^http:\/\/idp\.localhost:5556\//);
  await page.locator('input[name="login"]').fill(email);
  await page.locator('input[name="password"]').fill('Northwind-Passw0rd!');
  await page.locator('button[type="submit"]').click();
}

async function logInAtNorthwind(page: Page, email: string) {
  await page.goto('/login');
  await page.getByTestId('login-sso').click();
  await enterCompanyPassword(page, email);
}

/** Joins with an invitation. After the first run against a database the person is already a member. */
async function joinNorthwind(page: Page, email: string) {
  const { status, path } = await invite(demo, email);
  if (status === 409) return logInAtNorthwind(page, email);
  await page.goto(path);
  await page.getByTestId('signup-sso').click();
  await enterCompanyPassword(page, email);
}

test('invited colleagues join with their company login and share a workspace', async ({
  page,
  browser,
}) => {
  await joinNorthwind(page, 'maya@northwind.example');
  await expectSignedIn(page);
  const maya = await (await page.request.get('/api/auth/me')).json();
  expect(maya).toMatchObject({ name: 'Maya Lindqvist', workspaceName: 'Northwind Pharma' });

  const other = await browser.newContext();
  const colleague = await other.newPage();
  await joinNorthwind(colleague, 'omar@northwind.example');
  await expectSignedIn(colleague);
  const omar = await (await colleague.request.get('/api/auth/me')).json();
  expect(omar.id).not.toBe(maya.id);
  expect(omar.workspaceId).toBe(maya.workspaceId);
  await other.close();

  await page.getByTestId('logout').click();
  await expectAtLogin(page);
  await page.context().clearCookies();
  await logInAtNorthwind(page, 'maya@northwind.example');
  await expectSignedIn(page);
});

test('a company login without an invitation is refused', async ({ page }) => {
  await logInAtNorthwind(page, 'nina@northwind.example');
  await expect(page.getByTestId('login-not-invited')).toBeVisible();
  expect((await page.request.get('/api/auth/me')).status()).toBe(401);
});

test('a failed company login returns to the login page and says so', async ({ page }) => {
  // What an identity provider sends when the user cancels, without a login having been started here.
  await page.goto('/api/auth/sso/northwind/callback?error=access_denied&state=forged');
  await expect(page.getByTestId('login-sso-error')).toBeVisible();
  expect((await page.request.get('/api/auth/me')).status()).toBe(401);
});

test('the Signal Rx button leads to the email login', async ({ page }) => {
  await page.goto('/login');
  await page.getByTestId('login-signalrx').click();
  await expect(page).toHaveURL(/\/login\/email$/);
  await expect(page.getByTestId('login-email')).toBeVisible();
});

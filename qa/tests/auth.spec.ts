// Ships with the kit. It relies only on the auth conventions in .claude/kit/stack.md,
// so it holds for every product. If it fails, the app is wrong.
import {
  acceptInvitation,
  contosoAdmin,
  demo,
  expect,
  expectAtLogin,
  expectSignedIn,
  invite,
  logIn,
  newUser,
  openUsers,
  signUp,
  test,
} from './app';

test('an invited user can sign up, log out and log back in', async ({ page }) => {
  const user = newUser();
  await signUp(page, user);
  await expectSignedIn(page);

  await page.getByTestId('logout').click();
  await expectAtLogin(page);

  await logIn(page, user);
  await expectSignedIn(page);
});

test('the demo login works and survives a reload', async ({ page }) => {
  await logIn(page, demo);
  await expectSignedIn(page);
  await page.reload();
  await expectSignedIn(page);
});

test('a wrong password is refused', async ({ page }) => {
  await logIn(page, { ...demo, password: 'not-the-password' });
  await expect(page.getByTestId('login-error')).toBeVisible();
  await page.goto('/app');
  await expectAtLogin(page);
});

test('an admin invites someone, who can use the link once', async ({ page, browser }) => {
  const user = newUser();
  await logIn(page, contosoAdmin);
  await openUsers(page);
  await page.getByTestId('invite-email').fill(user.email);
  await page.getByTestId('invite-submit').click();
  const link = await page.getByTestId('invite-link').inputValue();
  await expect(page.getByTestId('invitations')).toContainText(user.email);

  const context = await browser.newContext();
  const invited = await context.newPage();
  await invited.goto(link);
  await acceptInvitation(invited, user);
  await expectSignedIn(invited);
  await context.close();

  await page.reload();
  await expect(page.getByTestId('members')).toContainText(user.email);

  const stranger = await (await browser.newContext()).newPage();
  await stranger.goto(link);
  await expect(stranger.getByTestId('invite-invalid')).toBeVisible();
  await stranger.context().close();
});

test('a cancelled invitation stops working', async ({ page, browser }) => {
  const user = newUser();
  const { path } = await invite(contosoAdmin, user.email);
  await logIn(page, contosoAdmin);
  await openUsers(page);
  const row = page.getByRole('row').filter({ hasText: user.email });
  await row.getByTestId('invite-revoke').click();
  await expect(row).toHaveCount(0);

  const context = await browser.newContext();
  const invited = await context.newPage();
  await invited.goto(path);
  await expect(invited.getByTestId('invite-invalid')).toBeVisible();
  await context.close();
});

test('nobody can sign up without an invitation', async ({ page }) => {
  await page.goto('/invite');
  await expect(page.getByTestId('invite-invalid')).toBeVisible();
  await page.goto('/signup');
  await expectAtLogin(page);
  const response = await page.request.post('/api/auth/signup', {
    data: { token: 'made-up', name: 'Nobody', password: 'Some-Passw0rd!' },
  });
  expect(response.status()).toBe(404);
});

test('members cannot manage users', async ({ page }) => {
  await signUp(page, newUser());
  await expectSignedIn(page);
  await expect(page.getByTestId('nav-organizations')).toHaveCount(0);
  await page.goto('/app/organizations/users');
  await expect(page).toHaveURL(/\/app$/);
  expect((await page.request.get('/api/people')).status()).toBe(403);
});

test('protected routes need a login', async ({ page }) => {
  await page.goto('/app');
  await expectAtLogin(page);
  expect((await page.request.get('/api/auth/me')).status()).toBe(401);
});

test('logging out ends access', async ({ page }) => {
  await logIn(page, demo);
  await expectSignedIn(page);
  expect((await page.request.get('/api/auth/me')).status()).toBe(200);

  await page.getByTestId('logout').click();
  await expectAtLogin(page);
  expect((await page.request.get('/api/auth/me')).status()).toBe(401);
  await page.goto('/app');
  await expectAtLogin(page);
});

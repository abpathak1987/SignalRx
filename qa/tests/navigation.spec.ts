import { demo, expect, expectSignedIn, logIn, newUser, signUp, test } from './app';

test('an admin moves around with the navigation panel', async ({ page }) => {
  await logIn(page, demo);
  await expectSignedIn(page);
  await expect(page.getByTestId('side-nav')).toContainText('Northwind Pharma');
  await expect(page.getByTestId('nav-dashboard')).toHaveAttribute('aria-current', 'page');

  await page.getByTestId('nav-datasets').click();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Datasets');
  await expect(page.getByTestId('nav-dashboard')).not.toHaveAttribute('aria-current');

  const organizations = page.getByTestId('nav-organizations');
  await expect(page.getByTestId('nav-organizations-users')).toBeHidden();
  await organizations.click();
  await page.getByTestId('nav-organizations-users').click();
  await expect(page).toHaveURL(/\/app\/organizations\/users$/);

  await page.reload();
  await expect(organizations).toHaveAttribute('aria-expanded', 'true');
  await organizations.click();
  await expect(page.getByTestId('nav-organizations-users')).toBeHidden();
});

test('the panel stays collapsed after a reload, and a dropdown expands it', async ({ page }) => {
  await logIn(page, demo);
  const panel = page.getByTestId('side-nav');
  const width = async () => (await panel.boundingBox())!.width;
  await expect.poll(width).toBeGreaterThan(200);

  await page.getByTestId('nav-toggle').click();
  await expect.poll(width).toBeLessThan(80);
  await page.reload();
  await expect.poll(width).toBeLessThan(80);

  await page.getByTestId('nav-submissions').click();
  await expect.poll(width).toBeGreaterThan(200);
  await expect(page.getByTestId('nav-submissions')).toHaveAttribute('aria-expanded', 'true');
});

test('members do not see the admin settings', async ({ page }) => {
  await signUp(page, newUser());
  await expectSignedIn(page);
  await expect(page.getByTestId('nav-submissions')).toBeVisible();
  await expect(page.getByTestId('side-nav')).not.toContainText('Admin settings');
  await expect(page.getByTestId('nav-organizations')).toHaveCount(0);

  await page.goto('/app/structures/templates');
  await expect(page).toHaveURL(/\/app$/);
});

test('the dropdowns hold the right links, and each opens its page', async ({ page }) => {
  const menus = {
    submissions: ['Pending'],
    organizations: ['Reports', 'Settings', 'Users', 'User activity log', 'Groups'],
    integrations: ['Connectors', 'Targets', 'Integration activity log'],
    elements: ['Field sets', 'Patterns', 'Lists', 'Powered lists'],
    structures: ['Folders', 'Templates', 'Views'],
  };
  await logIn(page, demo);
  await expectSignedIn(page);
  for (const [id, labels] of Object.entries(menus)) {
    await page.getByTestId(`nav-${id}`).click();
    const links = page.locator(`#nav-group-${id} a`);
    await expect(links).toHaveText(labels);
    for (const label of labels) {
      const link = links.getByText(label, { exact: true });
      await link.click();
      await expect(page.getByRole('heading', { level: 1 })).toHaveText(label);
      await expect(link).toHaveAttribute('aria-current', 'page');
    }
  }
});

test('on a phone the panel covers the page and closes after a choice', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 800 });
  await logIn(page, demo);
  await expectSignedIn(page);
  const toggle = page.getByTestId('nav-toggle');
  await expect(toggle).toHaveAttribute('aria-expanded', 'false');
  await toggle.click();
  await page.getByTestId('nav-datasets').click();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Datasets');
  await expect(toggle).toHaveAttribute('aria-expanded', 'false');
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(390);
});

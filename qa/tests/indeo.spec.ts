import type { Page } from '@playwright/test';
import { contosoAdmin, expect, expectSignedIn, logIn, newUser, signUp, test } from './app';

// Only Claude's part is scripted here, so that the tests need no API key. The backend tests cover the
// requests to Claude. The lists are saved for real.
async function script(page: Page, answer: object) {
  await page.route('**/api/indeo', (route) =>
    route.fulfill({
      json: route.request().method() === 'GET' ? { isEnabled: true, isConnected: true } : answer,
    }),
  );
}

function countryDraft() {
  return {
    id: null,
    kind: 'standard',
    name: `Country ${Math.random().toString(36).slice(2, 8)}`,
    description: null,
    type: 'dropdown',
    columns: ['Country'],
    rows: [['India'], ['USA'], ['UK'], ['France'], ['Japan']],
    updatedAt: null,
  };
}

async function askForCountries(page: Page) {
  await page.getByTestId('indeo-toggle').click();
  await expect(page.getByTestId('indeo-question')).toBeFocused();
  await page.keyboard.type('Add a list named Country with India, USA, UK, France and Japan');
  await page.keyboard.press('Enter');
}

test('an admin has Indeo fill in a list, then checks and saves it', async ({ page }) => {
  const draft = countryDraft();
  await script(page, { answer: 'Here is the list.', list: draft, pattern: null, isNew: true });
  await logIn(page, contosoAdmin);
  await expectSignedIn(page);
  await askForCountries(page);

  await expect(page).toHaveURL(/\/elements\/lists\/create$/);
  await expect(page.getByTestId('list-name')).toHaveValue(draft.name);
  await expect(page.getByTestId('list-rows')).toHaveText('5 rows');
  await expect(page.getByTestId('list-status')).toHaveText('Never saved');
  await expect(page.getByTestId('indeo-log')).toContainText('Here is the list.');

  await page.getByTestId('list-save').click();
  await expect(page.getByTestId('list-status')).toContainText('Saved');
  await page.reload();
  await expect(page.getByRole('textbox', { name: 'Country, row 5', exact: true })).toHaveValue('Japan');

  await page.getByTestId('back').click();
  const row = page.getByRole('row').filter({ hasText: draft.name });
  await row.getByTestId('list-actions').click();
  await page.getByRole('button', { name: 'Delete', exact: true }).click();
  await page.getByTestId('confirm-delete').click();
  await expect(row).toHaveCount(0);
});

test('an admin has Indeo fill in a pattern, then saves it', async ({ page }) => {
  const name = `Email code ${Math.random().toString(36).slice(2, 8)}`;
  const elements = [
    { type: 'constant', value: 'EML' },
    { type: 'variable', name: 'Brand' },
    { type: 'autoNumber', start: 1, digits: 4 },
  ];
  const settings = { description: null, delimiter: '-', isUnlocked: false, requiresUniqueness: true };
  const pattern = { id: null, name, elements, ...settings, updatedAt: null };
  await script(page, { answer: 'Here is the pattern.', list: null, pattern, isNew: true });
  await logIn(page, contosoAdmin);
  await page.getByTestId('indeo-toggle').click();
  await expect(page.getByTestId('indeo-question')).toBeFocused();
  await page.keyboard.type('Make a pattern for email codes');
  await page.keyboard.press('Enter');

  await expect(page).toHaveURL(/\/elements\/patterns\/create$/);
  await expect(page.getByTestId('pattern-name')).toHaveValue(name);
  await expect(page.getByTestId('pattern-unique')).toBeChecked();
  await page.getByTestId('pattern-save').click();
  await expect(page.getByTestId('pattern-status')).toHaveText('Saved');
  await page.reload();
  await expect(page.getByTestId('pattern-element')).toHaveCount(3);
  await expect(page.getByTestId('pattern-delimiter')).toHaveValue('-');
  const id = page.url().split('/').pop();
  expect((await page.request.post('/api/patterns/delete', { data: { ids: [id] } })).status()).toBe(204);
});

test('on a phone the panel makes way for the draft', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  const draft = countryDraft();
  await script(page, { answer: 'Here is the list.', list: draft, pattern: null, isNew: true });
  await logIn(page, contosoAdmin);
  await askForCountries(page);
  await expect(page.getByTestId('list-name')).toHaveValue(draft.name);
  await expect(page.getByTestId('indeo-panel')).toHaveCount(0);
  await page.getByTestId('indeo-toggle').click();
  await expect(page.getByTestId('indeo-log')).toContainText('Here is the list.');
});

test('the server offers Indeo to admins only', async ({ page }) => {
  await logIn(page, contosoAdmin);
  await expect(page.getByTestId('indeo-toggle')).toBeVisible();
  await page.getByTestId('logout').click();
  await expect(page).toHaveURL(/\/login/);
  await signUp(page, newUser());
  await expectSignedIn(page);
  await expect(page.getByTestId('indeo-toggle')).toHaveCount(0);
  expect((await page.request.get('/api/indeo')).status()).toBe(403);
});

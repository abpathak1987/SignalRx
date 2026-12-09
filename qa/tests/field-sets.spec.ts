import type { Page } from '@playwright/test';
import { contosoAdmin, expect, expectSignedIn, logIn, test } from './app';

// Each test uses its own names, because they share Contoso's workspace.
const unique = (name: string) => `${name} ${Math.random().toString(36).slice(2, 8)}`;
const row = (page: Page, name: string) => page.getByRole('row').filter({ hasText: name });
const fieldRows = (page: Page) => page.getByTestId('field-row');

/** Creates what the fields use through the API, as the pages for them are tested elsewhere. */
async function createListAndPattern(page: Page) {
  const list = await page.request.post('/api/lists', {
    data: {
      name: unique('Region'),
      type: 'drillDown',
      columns: ['Region', 'Country'],
      rows: [['Asia', 'India']],
    },
  });
  const pattern = await page.request.post('/api/patterns', {
    data: { name: unique('Web code'), elements: [{ type: 'constant', value: 'WEB' }] },
  });
  expect(list.status()).toBe(201);
  expect(pattern.status()).toBe(201);
  return { list: await list.json(), pattern: await pattern.json() };
}

async function addField(page: Page, name: string, type: string) {
  await page.getByTestId('add-field').click();
  await page.getByTestId('field-name').fill(name);
  await page.getByTestId('field-type').selectOption(type);
}

test('an admin builds a field set, and the lists it uses are protected', async ({ page }) => {
  const name = unique('Paid search');
  await logIn(page, contosoAdmin);
  await expectSignedIn(page);
  const { list, pattern } = await createListAndPattern(page);

  await page.getByTestId('nav-elements').click();
  await page.getByTestId('nav-elements-field-sets').click();
  await expect(page.getByTestId('field-sets')).toBeVisible();
  await page.getByTestId('field-sets-create').click();
  await expect(page.getByTestId('fields-empty')).toBeVisible();
  await page.getByTestId('field-set-name').fill(name);
  await page.getByTestId('field-set-settings').click();
  await page.getByTestId('field-set-description').fill('For search ads');
  await page.getByTestId('field-set-settings-apply').click();

  await addField(page, 'Campaign', 'Text');
  await page.getByTestId('field-required').check();
  await page.getByTestId('field-apply').click();
  await addField(page, 'Country', 'List');
  await page.getByLabel('List', { exact: true }).selectOption({ label: list.name });
  await page.getByLabel('Column').selectOption('Country');
  await page.getByTestId('field-apply').click();
  await addField(page, 'Code', 'Autofill');
  await page.getByTestId('field-apply').click();
  await expect(page.getByTestId('field-error')).toHaveText('Choose a pattern.');
  await page.getByLabel('Pattern').selectOption({ label: pattern.name });
  await page.getByTestId('field-apply').click();
  await addField(page, 'Label', 'Concatenation');
  await page.getByLabel('Add a field to join').selectOption('Campaign');
  await page.getByLabel('Add a field to join').selectOption('Country');
  await page.getByLabel('Delimiter').selectOption('_');
  await page.getByTestId('field-apply').click();
  await expect(fieldRows(page)).toHaveCount(4);
  await expect(page.getByTestId('field-set-count')).toHaveText('4 fields');

  await page.getByTestId('field-set-save').click();
  await expect(page.getByTestId('field-set-status')).toContainText('Saved');
  await expect(page).toHaveURL(/field-sets\/[0-9a-f-]{36}$/);
  await page.reload();
  await expect(fieldRows(page).nth(1)).toContainText(`${list.name}, column Country`);
  await expect(fieldRows(page).nth(3)).toContainText('Campaign, Country, with underscore');

  // Renaming a field changes it in the concatenation too.
  await fieldRows(page).nth(0).getByRole('button', { name: 'Campaign', exact: true }).click();
  await page.getByTestId('field-name').fill('Campaign name');
  await page.getByTestId('field-apply').click();
  await expect(fieldRows(page).nth(3)).toContainText('Campaign name, Country');
  await page.getByTestId('field-set-save').click();
  await expect(page.getByTestId('field-set-status')).toContainText('Saved');

  await page.getByTestId('back').click();
  await expect(row(page, name)).toContainText('For search ads');
  await expect(row(page, name).getByTestId('field-set-lists')).toContainText(list.name);

  // A list that a field set uses cannot be deleted.
  await page.getByTestId('nav-elements-lists').click();
  await expect(row(page, list.name).getByTestId('list-field-sets')).toContainText(name);
  await row(page, list.name).getByTestId('list-actions').click();
  await page.getByRole('button', { name: 'Delete', exact: true }).click();
  await page.getByTestId('confirm-delete').click();
  await expect(page.getByTestId('delete-error')).toContainText(`used in the field set “${name}”`);
  await page.keyboard.press('Escape');

  await page.getByTestId('nav-elements-field-sets').click();
  await row(page, name).getByTestId('field-set-actions').click();
  await page.getByRole('button', { name: 'Delete', exact: true }).click();
  await page.getByTestId('confirm-delete').click();
  await expect(row(page, name)).toHaveCount(0);
  expect((await page.request.post('/api/lists/delete', { data: { ids: [list.id] } })).status()).toBe(204);
  expect((await page.request.post('/api/patterns/delete', { data: { ids: [pattern.id] } })).status()).toBe(204);
});

test('the field set editor explains what is wrong', async ({ page }) => {
  await logIn(page, contosoAdmin);
  await expectSignedIn(page);
  await page.goto('/app/elements/field-sets/create');
  await addField(page, 'Campaign', 'Text');
  await page.getByTestId('field-apply').click();
  await addField(page, 'campaign', 'Number');
  await page.getByTestId('field-apply').click();
  await expect(page.getByTestId('field-error')).toContainText('different name');
  await page.getByRole('button', { name: 'Cancel' }).click();

  await page.getByTestId('field-set-save').click();
  await expect(page.locator('#field-set-name-error')).toHaveText('Enter a name.');
  await page.getByTestId('back').click();
  await page.getByTestId('leave').click();
  await expect(page.getByTestId('field-sets')).toBeVisible();
});

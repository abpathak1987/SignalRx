import type { Page } from '@playwright/test';
import { contosoAdmin, expect, expectSignedIn, logIn, test } from './app';

// Each test uses its own names, because they share Contoso's workspace.
const unique = (name: string) => `${name} ${Math.random().toString(36).slice(2, 8)}`;

async function openLists(page: Page) {
  await logIn(page, contosoAdmin);
  await expectSignedIn(page);
  await page.getByTestId('nav-elements').click();
  await page.getByTestId('nav-elements-lists').click();
  await expect(page.getByTestId('lists')).toBeVisible();
}

async function create(page: Page, name: string, type: string, description = '') {
  await page.getByTestId('lists-create').click();
  await page.getByTestId('list-name').fill(name);
  await page.getByTestId('list-description').fill(description);
  await page.getByRole('radio', { name: type }).check();
  await page.getByTestId('list-save').click();
  await expect(page.getByTestId('list-form')).toHaveCount(0);
}

const row = (page: Page, name: string) => page.getByRole('row').filter({ hasText: name });

test('an admin creates, edits and deletes a list', async ({ page }) => {
  const name = unique('Channel');
  await openLists(page);
  await create(page, name, 'Drill-down', 'Where it runs');
  await page.reload();
  await expect(row(page, name)).toContainText('Where it runs');
  await expect(row(page, name)).toContainText('Drill-down');
  await expect(row(page, name)).toContainText('Carlos Vega');

  await row(page, name).getByTestId('list-actions').click();
  await page.getByRole('button', { name: 'Edit', exact: true }).click();
  await expect(page.getByTestId('list-name')).toHaveValue(name);
  await page.getByTestId('list-name').fill(`${name} renamed`);
  await page.getByTestId('list-save').click();
  await expect(row(page, `${name} renamed`)).toBeVisible();

  await row(page, name).getByTestId('list-actions').click();
  await page.getByRole('button', { name: 'Delete', exact: true }).click();
  await page.getByTestId('lists-confirm-delete').click();
  await expect(row(page, name)).toHaveCount(0);
  await page.reload();
  await expect(page.getByTestId('lists')).toBeVisible();
  await expect(row(page, name)).toHaveCount(0);
});

test('the form explains what is wrong', async ({ page }) => {
  const name = unique('Brand');
  await openLists(page);
  await page.getByTestId('lists-create').click();
  await page.getByTestId('list-save').click();
  await expect(page.getByText('Enter a name.')).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(page.getByTestId('list-form')).toHaveCount(0);

  await create(page, name, 'Dropdown');
  await page.getByTestId('lists-create').click();
  await page.getByTestId('list-name').fill(name.toUpperCase());
  await page.getByTestId('list-save').click();
  await expect(page.getByTestId('list-error')).toContainText('already exists');
  await page.getByRole('button', { name: 'Cancel' }).click();

  await page.getByTestId('lists-search').fill(name);
  await page.getByLabel('Select all lists').check();
  await page.getByTestId('lists-delete-selected').click();
  await page.getByTestId('lists-confirm-delete').click();
  await expect(row(page, name)).toHaveCount(0);
});

test('the column choice is applied and remembered', async ({ page }) => {
  await openLists(page);
  const header = (name: string) => page.getByRole('columnheader', { name });
  const picker = page.getByTestId('column-picker');
  await expect(header('Created by')).toHaveCount(0);

  await page.getByTestId('columns').click();
  await picker.getByLabel('Created by').check();
  await picker.getByRole('button', { name: 'Cancel' }).click();
  await expect(picker).toBeHidden();
  await expect(header('Created by')).toHaveCount(0);

  await page.getByTestId('columns').click();
  await picker.getByLabel('Select all').check();
  await picker.getByRole('button', { name: 'Apply' }).click();
  await expect(header('Created by')).toBeVisible();
  await page.reload();
  await expect(header('Created by')).toBeVisible();

  await page.getByTestId('columns').click();
  await picker.getByRole('button', { name: 'Reset' }).click();
  await picker.getByRole('button', { name: 'Apply' }).click();
  await expect(header('Created by')).toHaveCount(0);
});

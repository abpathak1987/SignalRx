import type { Page } from '@playwright/test';
import { contosoAdmin, expect, expectSignedIn, logIn, test } from './app';

// Each test uses its own names, because they share Contoso's workspace.
const unique = (name: string) => `${name} ${Math.random().toString(36).slice(2, 8)}`;
const row = (page: Page, name: string) => page.getByRole('row').filter({ hasText: name });
const element = (page: Page, number: number) => page.getByTestId('pattern-element').nth(number - 1);
const preview = (page: Page) => page.getByTestId('pattern-preview');

async function openPatterns(page: Page) {
  await logIn(page, contosoAdmin);
  await expectSignedIn(page);
  await page.getByTestId('nav-elements').click();
  await page.getByTestId('nav-elements-patterns').click();
  await expect(page.getByTestId('patterns')).toBeVisible();
}

test('an admin creates, edits and deletes a pattern', async ({ page }) => {
  const name = unique('Web code');
  await openPatterns(page);
  await page.getByTestId('patterns-create').click();
  await expect(page.getByTestId('pattern-save')).toBeDisabled();
  await page.getByTestId('pattern-name').fill(name);
  await page.getByTestId('pattern-description').fill('For links');

  // The new element gets the focus.
  await page.getByTestId('add-constant').click();
  await expect(page.locator('#element-0')).toBeFocused();
  await page.keyboard.type('SRX');
  await page.getByTestId('add-variable').click();
  await expect(page.locator('#element-1')).toBeFocused();
  await page.keyboard.type('Channel');
  await page.getByTestId('add-autoNumber').click();
  await element(page, 3).getByLabel('Start at').fill('12');
  await element(page, 3).getByLabel('Minimum digits').fill('4');
  await page.getByTestId('add-date').click();
  await element(page, 4).getByLabel('Format').selectOption('yyyy');
  await page.getByTestId('add-random').click();
  await element(page, 5).getByLabel('Length').fill('6');
  await element(page, 5).getByLabel('Characters').selectOption('Digits');
  await page.getByTestId('pattern-delimiter').selectOption('_');
  await page.getByTestId('pattern-unlocked').check();
  await page.getByTestId('pattern-unique').check();
  await expect(preview(page)).toHaveText(/^\s*SRX\s*_\s*\{Channel\}\s*_\s*0012\s*_\s*\d{4}\s*_\s*\d{6}\s*$/);

  await element(page, 2).getByRole('button', { name: 'Move up' }).click();
  await expect(element(page, 1)).toContainText('Variable');
  await page.getByTestId('pattern-save').click();
  await expect(page).toHaveURL(/patterns\/[0-9a-f-]{36}$/);
  await expect(page.getByTestId('pattern-status')).toHaveText('Saved');

  await page.reload();
  await expect(preview(page)).toHaveText(/^\s*\{Channel\}\s*_\s*SRX\s*_\s*0012/);
  await expect(element(page, 5).getByLabel('Characters')).toHaveValue('digits');
  await expect(page.getByTestId('pattern-delimiter')).toHaveValue('_');
  await expect(page.getByTestId('pattern-unlocked')).toBeChecked();
  await expect(page.getByTestId('pattern-unique')).toBeChecked();
  await page.getByTestId('back').click();
  await expect(row(page, name)).toContainText('For links');

  await row(page, name).getByTestId('pattern-actions').click();
  await page.getByRole('link', { name: 'Edit', exact: true }).click();
  await page.getByTestId('pattern-name').fill(`${name} renamed`);
  await element(page, 5).getByRole('button', { name: 'Remove' }).click();
  await expect(page.getByTestId('pattern-element')).toHaveCount(4);
  await page.getByTestId('pattern-save').click();
  await expect(page.getByTestId('pattern-status')).toHaveText('Saved');
  await page.getByTestId('back').click();
  await page.getByTestId('patterns-search').fill(`${name} renamed`);
  await expect(page.getByTestId('patterns-count')).toHaveText('1 item');

  await row(page, name).getByTestId('pattern-actions').click();
  await page.getByRole('button', { name: 'Delete', exact: true }).click();
  await page.getByTestId('confirm-delete').click();
  await expect(row(page, name)).toHaveCount(0);
  await page.reload();
  await expect(page.getByTestId('patterns')).toBeVisible();
  await expect(row(page, name)).toHaveCount(0);
});

test('the pattern editor explains what is wrong', async ({ page }) => {
  const name = unique('Print code');
  await openPatterns(page);
  await page.getByTestId('patterns-create').click();
  await page.getByTestId('add-constant').click();
  await page.getByTestId('pattern-save').click();
  await expect(page.getByText('Enter a name.')).toBeVisible();
  await page.getByTestId('pattern-name').fill(name);
  await page.getByTestId('pattern-save').click();
  await expect(element(page, 1)).toContainText('Enter the text.');
  await element(page, 1).getByRole('button', { name: 'Remove' }).click();
  await page.getByTestId('pattern-save').click();
  await expect(page.getByTestId('pattern-error')).toHaveText('Add at least one element.');
  await page.getByTestId('add-random').click();
  await page.getByTestId('pattern-save').click();
  await expect(page.getByTestId('pattern-status')).toHaveText('Saved');

  await page.getByTestId('back').click();
  await page.getByTestId('patterns-create').click();
  await page.getByTestId('pattern-name').fill(name.toUpperCase());
  await page.getByTestId('add-date').click();
  await page.getByTestId('pattern-save').click();
  await expect(page.getByTestId('pattern-error')).toContainText('already exists');
  await page.getByTestId('back').click();
  await page.getByRole('button', { name: 'Keep editing' }).click();
  await expect(page.getByTestId('pattern-name')).toHaveValue(name.toUpperCase());
  await page.getByTestId('back').click();
  await page.getByTestId('leave').click();

  await page.getByTestId('patterns-search').fill(name);
  await page.getByLabel('Select all patterns').check();
  await page.getByTestId('patterns-delete-selected').click();
  await page.getByTestId('confirm-delete').click();
  await expect(row(page, name)).toHaveCount(0);
});

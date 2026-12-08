import type { Locator, Page } from '@playwright/test';
import { contosoAdmin, expect, expectSignedIn, logIn, test } from './app';

// Each test uses its own names, because they share Contoso's workspace.
const unique = (name: string) => `${name} ${Math.random().toString(36).slice(2, 8)}`;

// Lists and powered lists are separate, but work the same.
const sections = ['lists', 'powered-lists'];

async function openLists(page: Page, section = 'lists') {
  await logIn(page, contosoAdmin);
  await expectSignedIn(page);
  await page.getByTestId('nav-elements').click();
  await page.getByTestId(`nav-elements-${section}`).click();
  await expect(page).toHaveURL(new RegExp(`/elements/${section}$`));
  await expect(page.getByTestId('lists')).toBeVisible();
}

async function create(page: Page, name: string) {
  await page.getByTestId('lists-create').click();
  await page.getByTestId('list-name').fill(name);
  await page.getByTestId('list-save').click();
  await expect(page.getByTestId('list-status')).toContainText('Saved');
  await page.getByTestId('back').click();
}

async function remove(page: Page, name: string) {
  await row(page, name).getByTestId('list-actions').click();
  await page.getByRole('button', { name: 'Delete', exact: true }).click();
  await page.getByTestId('confirm-delete').click();
  await expect(row(page, name)).toHaveCount(0);
}

/** Pastes as if the cells were copied from a spreadsheet. */
async function paste(cell: Locator, text: string) {
  await cell.evaluate((input, text) => {
    const clipboardData = new DataTransfer();
    clipboardData.setData('text/plain', text);
    input.dispatchEvent(new ClipboardEvent('paste', { clipboardData, bubbles: true, cancelable: true }));
  }, text);
}

const row = (page: Page, name: string) => page.getByRole('row').filter({ hasText: name });
const cell = (page: Page, column: string, number: number) =>
  page.getByRole('textbox', { name: `${column}, row ${number}`, exact: true });

for (const section of sections) {
  test.describe(section, () => {
    test('an admin creates, edits and deletes a list with values', async ({ page }) => {
      const name = unique('Channel');
      await openLists(page, section);
      await page.getByTestId('lists-create').click();
      await expect(page.getByTestId('list-status')).toHaveText('Never saved');
      await expect(page.getByTestId('list-save')).toBeDisabled();

      await page.getByTestId('list-name').fill(name);
      await page.getByTestId('list-settings').click();
      await page.getByTestId('list-description').fill('Where it runs');
      await page.getByTestId('list-settings-apply').click();
      await page.getByLabel('Name of column 1').fill('Channel');
      await cell(page, 'Channel', 1).fill('Email');
      await page.keyboard.press('Enter');
      await page.keyboard.type('Web');
      await expect(page.getByTestId('list-rows')).toHaveText('2 rows');
      await page.getByTestId('list-save').click();
      await expect(page.getByTestId('list-status')).toContainText('Saved');
      await expect(page).toHaveURL(new RegExp(`/elements/${section}/[0-9a-f-]{36}$`));

      await page.reload();
      await expect(cell(page, 'Channel', 2)).toHaveValue('Web');
      await page.getByTestId('back').click();
      await expect(row(page, name)).toContainText('Where it runs');
      await expect(row(page, name)).toContainText('Dropdown');
      await expect(row(page, name)).toContainText('Carlos Vega');

      await row(page, name).getByTestId('list-actions').click();
      await page.getByRole('link', { name: 'Edit', exact: true }).click();
      await expect(page.getByTestId('list-name')).toHaveValue(name);
      await page.getByTestId('list-name').fill(`${name} renamed`);
      await cell(page, 'Channel', 1).fill('');
      await page.getByTestId('list-save').click();
      await expect(page.getByTestId('list-status')).toContainText('Saved');
      await expect(cell(page, 'Channel', 1)).toHaveValue('Web');
      await page.getByTestId('back').click();
      await expect(row(page, `${name} renamed`)).toBeVisible();

      await remove(page, name);
      await page.reload();
      await expect(page.getByTestId('lists')).toBeVisible();
      await expect(row(page, name)).toHaveCount(0);
    });

    test('a drill-down list takes levels from a spreadsheet', async ({ page }) => {
      const name = unique('Region');
      await openLists(page, section);
      await page.getByTestId('lists-create').click();
      await page.getByTestId('list-name').fill(name);
      await paste(cell(page, 'Column 1', 1), 'Europe\tSpain');
      await expect(page.getByTestId('list-paste-error')).toBeVisible();

      await page.getByTestId('list-type').selectOption('Drill-down');
      await paste(cell(page, 'Column 1', 1), 'Europe\tSpain\tMadrid\r\nEurope\tFrance\tParis\r\n');
      await expect(page.getByTestId('list-paste-error')).toHaveCount(0);
      await expect(page.getByTestId('list-columns')).toHaveText('3 columns');
      await page.getByRole('button', { name: 'Actions for Column 2' }).click();
      await page.getByRole('button', { name: 'Delete column' }).click();
      await page.getByTestId('list-save').click();
      await expect(page.getByTestId('list-status')).toContainText('Saved');
      await expect(page.getByTestId('list-type')).toHaveText('Drill-down');

      await page.reload();
      await expect(cell(page, 'Column 3', 2)).toHaveValue('Paris');
      await page.getByTestId('back').click();
      await remove(page, name);
    });

    for (const type of ['Dependent', 'Drill-down']) {
      test(`a ${type} list gets a new column after a value in the last one`, async ({ page }) => {
        const name = unique('Market');
        const heading = (number: number) => page.getByLabel(`Name of column ${number}`, { exact: true });
        await openLists(page, section);
        await page.getByTestId('lists-create').click();
        await page.getByTestId('list-name').fill(name);
        await cell(page, 'Column 1', 1).fill('Europe');
        await page.keyboard.press('Tab');
        await expect(heading(2)).toHaveCount(0); // a dropdown has one column

        await page.getByTestId('list-type').selectOption(type);
        await cell(page, 'Column 2', 1).click();
        await cell(page, 'Column 1', 2).click();
        await expect(heading(3)).toHaveCount(0); // nothing was entered
        await cell(page, 'Column 2', 1).fill('Spain');
        await page.keyboard.press('Tab');
        await expect(cell(page, 'Column 3', 1)).toBeFocused();
        await page.keyboard.type('Madrid');
        await cell(page, 'Column 1', 2).click();
        await expect(heading(4)).toBeVisible();
        await expect(heading(5)).toHaveCount(0);

        await page.getByTestId('list-save').click();
        await expect(page.getByTestId('list-status')).toContainText('Saved');
        await page.reload();
        await expect(cell(page, 'Column 3', 1)).toHaveValue('Madrid');
        await expect(heading(4)).toHaveCount(0);

        // Up to the limit of 10 columns, and an unused column is not a change.
        await cell(page, 'Column 3', 1).click();
        await page.keyboard.press('Tab');
        await expect(cell(page, 'Column 4', 1)).toBeFocused();
        await expect(page.getByTestId('list-save')).toBeDisabled();
        for (let column = 4; column <= 10; column++) {
          await expect(cell(page, `Column ${column}`, 1)).toBeFocused();
          await page.keyboard.type(`Level ${column}`);
          await page.keyboard.press('Tab');
        }
        await expect(cell(page, 'Column 1', 2)).toBeFocused();
        await expect(heading(11)).toHaveCount(0);
        await page.getByTestId('list-save').click();
        await expect(page.getByTestId('list-status')).toContainText('Saved');
        await page.getByTestId('back').click();
        await remove(page, name);
      });
    }

    test('the editor explains what is wrong', async ({ page }) => {
      const name = unique('Brand');
      await openLists(page, section);
      await create(page, name);
      await page.getByTestId('lists-create').click();
      await cell(page, 'Column 1', 1).fill('Alpha');
      await page.getByTestId('list-save').click();
      await expect(page.getByText('Enter a name.')).toBeVisible();

      await page.getByTestId('list-name').fill(name.toUpperCase());
      await cell(page, 'Column 1', 3).fill('ALPHA');
      await page.getByTestId('list-save').click();
      await expect(page.getByTestId('list-error')).toHaveText('Row 3 is the same as row 1.');
      await expect(cell(page, 'Column 1', 3)).toHaveAttribute('aria-invalid', 'true');

      await cell(page, 'Column 1', 3).fill('Beta');
      await page.getByTestId('list-save').click();
      await expect(page.getByTestId('list-error')).toContainText('already exists');

      await page.getByTestId('back').click();
      await page.getByRole('button', { name: 'Keep editing' }).click();
      await expect(cell(page, 'Column 1', 3)).toHaveValue('Beta');
      await page.getByTestId('back').click();
      await page.getByTestId('leave').click();

      await page.getByTestId('lists-search').fill(name);
      await page.getByLabel(/^Select all /).check();
      await page.getByTestId('lists-delete-selected').click();
      await page.getByTestId('confirm-delete').click();
      await expect(row(page, name)).toHaveCount(0);
    });

    test('the column choice is applied and remembered', async ({ page }) => {
      await openLists(page, section);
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
  });
}

test('a powered list does not show up in Lists', async ({ page }) => {
  const name = unique('Vendor');
  await openLists(page, 'powered-lists');
  await create(page, name);
  await expect(row(page, name)).toBeVisible();
  await page.getByTestId('nav-elements-lists').click();
  await expect(page.getByRole('heading', { name: 'Lists', exact: true })).toBeVisible();
  await expect(page.getByTestId('lists')).toBeVisible();
  await expect(row(page, name)).toHaveCount(0);
  await page.getByTestId('nav-elements-powered-lists').click();
  await remove(page, name);
});

test('a list can have 1,000 rows of 10 long values', async ({ page }) => {
  const name = unique('Large');
  await openLists(page);
  await page.getByTestId('lists-create').click();
  await page.getByTestId('list-name').fill(name);
  await page.getByTestId('list-type').selectOption('Dependent');
  const line = (number: number) =>
    Array.from({ length: 10 }, (_, column) => `${number}-${column} `.padEnd(200, 'é')).join('\t');
  await paste(cell(page, 'Column 1', 1), Array.from({ length: 1000 }, (_, i) => line(i)).join('\n'));
  await expect(page.getByTestId('list-rows')).toHaveText('1000 rows');
  await page.getByTestId('list-save').click();
  // The browser needs several seconds to draw 10,000 cells.
  await expect(page.getByTestId('list-status')).toContainText('Saved', { timeout: 20_000 });
  await page.getByTestId('back').click();
  await remove(page, name);
});

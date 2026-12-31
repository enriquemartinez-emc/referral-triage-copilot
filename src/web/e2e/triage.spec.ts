import { fileURLToPath } from 'node:url';
import { expect, test } from '@playwright/test';

const samplePdf = fileURLToPath(new URL('../../../data/samples/R-001.pdf', import.meta.url));

test('a clinician adds a PDF letter, checks a quote and approves the proposal', async ({
  page,
}) => {
  await page.goto('/');
  await page.getByRole('link', { name: 'Add referral' }).click();
  await page.getByLabel('Patient').selectOption({ label: 'Astrid Fjellheim' });
  await page.getByLabel('Subject').fill('Chest pain');
  await page.getByLabel('Sent by').fill('Dr Priya Holt');
  await page.getByLabel('Letter as PDF').setInputFiles(samplePdf);
  await page.getByRole('button', { name: 'Add referral' }).click();

  await page.getByRole('button', { name: 'Get AI proposal' }).click();
  await expect(page.getByRole('region', { name: 'What the AI looked up' })).toContainText(
    'Guideline: Chest pain',
  );
  await page.getByRole('button', { name: /the longest episode/i }).click();
  await expect(page.getByTestId('pdf-highlight').first()).toBeVisible();

  await page.getByRole('button', { name: 'Approve: Emergency' }).click();
  await expect(page.getByText('Final decision')).toBeVisible();
});

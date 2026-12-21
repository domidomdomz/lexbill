import { expect, test } from '@playwright/test';

// Minimal valid 1x1 transparent PNG for receipt upload verification.
const TINY_PNG_BASE64 =
  'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=';

test.describe('LexBill full legal billing journey', () => {
  test('demo login -> conflict check -> lead -> matter -> timer & receipt -> invoice -> outbox -> /i/:token -> payment -> reports', async ({
    page,
  }, testInfo) => {
    const runId = `${testInfo.project.name}-${Date.now().toString(36)}`;
    const leadTitle = `E2E Commercial Lease ${runId}`;
    const timerDesc = `E2E contract review ${runId}`;
    const expenseDesc = `E2E court filing fee ${runId}`;

    // 1. /demo one-click login as Managing Partner (FirmAdmin)
    await page.goto('/demo');
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
    await page
      .getByRole('button', { name: /Sign in as Managing Partner \(FirmAdmin\)/i })
      .click();
    await expect(page).toHaveURL(/\/app\/dashboard/);

    // 2. Conflict Check
    await page.goto('/app/conflicts');
    await expect(page.getByRole('heading', { name: /Conflict Check/i })).toBeVisible();
    await page.locator('#conflictQuery').fill('Horizon');
    await page.getByRole('button', { name: /Run Conflict Check/i }).click();
    await expect(
      page.getByText(/Potential Opposing Party Conflict|Potential Matches Found|No Conflicts Found/i),
    ).toBeVisible();

    // 3. Create Lead & Convert to Matter
    await page.goto('/app/leads');
    await expect(page.getByRole('heading', { name: /Leads Pipeline/i })).toBeVisible();
    await page.getByRole('button', { name: /\+ New Lead/i }).click();
    await page.locator('#leadTitle').fill(leadTitle);

    const leadContactSelect = page.locator('#leadContact');
    await expect(leadContactSelect.locator('option')).not.toHaveCount(1);
    const chosenContactValue = await leadContactSelect
      .locator('option')
      .nth(1)
      .getAttribute('value');
    expect(chosenContactValue).toBeTruthy();
    await leadContactSelect.selectOption(chosenContactValue!);

    await page.locator('#leadValue').fill('12500');
    await page.locator('#leadSource').fill('Playwright E2E');
    await page.getByRole('button', { name: /Create Lead/i }).click();

    const leadCard = page.locator('article', { hasText: leadTitle }).first();
    await expect(leadCard).toBeVisible();
    await leadCard.getByRole('button', { name: /Convert to Matter/i }).click();

    const convertClientSelect = leadCard.locator('#convertClient');
    if (!(await convertClientSelect.inputValue())) {
      await convertClientSelect.selectOption(chosenContactValue!);
    }
    await leadCard.getByRole('button', { name: /Confirm Conversion/i }).click();

    await expect(page).toHaveURL(/\/app\/matters\/[0-9a-f-]+/i);
    const matterId = page.url().split('/app/matters/')[1]?.split(/[?#]/)[0] ?? '';
    expect(matterId).toBeTruthy();

    // 4a. Start & Stop Live Timer
    await page.goto(`/app/time?matterId=${matterId}`);
    await expect(page.getByRole('heading', { name: /\+ Log Time/i })).toBeVisible();

    // If a previous timer is somehow running, stop it first so we start clean.
    const existingStopBtn = page.getByRole('button', { name: /Stop & Save Timer/i });
    if (await existingStopBtn.isVisible().catch(() => false)) {
      await existingStopBtn.click();
      await expect(page.locator('#timerMatter')).toBeVisible();
    }

    await page.locator('#timerMatter').selectOption(matterId);
    await page.locator('#timerNote').fill(timerDesc);
    await page.getByRole('button', { name: /Start Live Timer/i }).click();

    await expect(page.getByText('Running', { exact: true }).first()).toBeVisible();
    await page.locator('#stopDescription').fill(timerDesc);
    await page.getByRole('button', { name: /Stop & Save Timer/i }).click();
    await expect(page.getByRole('status')).toBeVisible();

    // 4b. Log Expense with Receipt Attachment
    await page.goto(`/app/expenses?matterId=${matterId}`);
    await expect(page.getByRole('heading', { name: /Expenses & Receipts/i })).toBeVisible();
    await page.locator('#expenseMatter').selectOption(matterId);
    await page.locator('#expenseAmount').fill('175');
    await page.locator('#expenseDescription').fill(expenseDesc);

    const receiptInput = page.locator('input[aria-label="Choose receipt from gallery or PDF"]');
    await receiptInput.setInputFiles({
      name: `receipt-${runId}.png`,
      mimeType: 'image/png',
      buffer: Buffer.from(TINY_PNG_BASE64, 'base64'),
    });

    await page.getByRole('button', { name: /Save Expense/i }).click();
    await expect(page.getByRole('status')).toBeVisible();

    // 5. Draft -> Finalize -> Send Invoice
    await page.goto(`/app/invoices/new?matterId=${matterId}`);
    await expect(page.getByRole('heading', { name: /New Draft Invoice/i })).toBeVisible();
    await expect(page.getByText(timerDesc)).toBeVisible();
    await expect(page.getByText(expenseDesc)).toBeVisible();

    await page.getByRole('button', { name: /Create Draft Invoice/i }).click();
    await expect(page).toHaveURL(/\/app\/invoices\/[0-9a-f-]+/i);

    await page.getByRole('button', { name: /Finalize Invoice/i }).click();
    await page.getByRole('button', { name: /Confirm & Finalize/i }).click();
    await expect(page.getByText('Finalized', { exact: true })).toBeVisible();

    const invoiceNumberHeading = (await page.getByRole('heading', { level: 1 }).textContent())?.trim() ?? '';
    expect(invoiceNumberHeading).not.toBe('Draft Invoice');

    await page.getByRole('button', { name: /^Send Invoice$/i }).click();
    const sendForm = page.locator('form[aria-label="Send invoice form"]');
    await expect(sendForm).toBeVisible();
    const recipientInput = sendForm.locator('#sendToEmail');
    if (!(await recipientInput.inputValue())) {
      await recipientInput.fill('client-e2e@example.com');
    }
    await sendForm.getByRole('button', { name: /Send Now/i }).click();

    const outboxLink = page.getByRole('link', { name: /Open in Demo Outbox/i });
    await expect(outboxLink).toBeVisible();

    // 6. Demo Outbox -> /i/:token Public Client View
    await outboxLink.click();
    await expect(page).toHaveURL(/\/app\/demo-outbox/);

    const clientInvoiceLink = page.getByRole('link', { name: /Open Client Invoice/i });
    await expect(clientInvoiceLink).toBeVisible();
    const clientInvoiceHref = await clientInvoiceLink.getAttribute('href');
    expect(clientInvoiceHref).toMatch(/^\/i\/[A-Za-z0-9_-]{16,}/);

    await page.goto(clientInvoiceHref!);
    await expect(page.getByText(new RegExp(`Invoice\\s+${invoiceNumberHeading}`))).toBeVisible();
    await expect(page.getByText(timerDesc).locator('visible=true').first()).toBeVisible();
    await expect(page.getByText(expenseDesc).locator('visible=true').first()).toBeVisible();

    // 7. Record & Allocate Payment
    await page.goto('/app/payments');
    await expect(page.getByRole('heading', { name: /Payments & Allocations/i })).toBeVisible();
    await page.getByRole('button', { name: /\+ Record Payment/i }).click();
    await page.locator('#pay-client').selectOption(chosenContactValue!);
    await page.locator('#pay-amount').fill('50');

    const targetAllocationInput = page
      .locator('div.rounded-lg', { hasText: invoiceNumberHeading })
      .getByPlaceholder('0.00')
      .first();
    await expect(targetAllocationInput).toBeVisible();
    await targetAllocationInput.fill('50');
    await page.getByRole('button', { name: /Save Payment/i }).click();
    await expect(page.getByText(/Payment recorded/i)).toBeVisible();

    // 8. Financial Reports
    await page.goto('/app/reports');
    await expect(page.getByRole('heading', { name: /Financial Reports/i })).toBeVisible();
    await expect(page.getByText(/Total WIP/i).first()).toBeVisible();

    await page.getByRole('button', { name: /A\/R Aging/i }).click();
    await expect(page.getByText(/Current|1–30 Days|Total Outstanding/i).first()).toBeVisible();

    await page.getByRole('button', { name: /Billed vs\. Collected/i }).click();
    await expect(page.getByText(/Billed|Collected/i).first()).toBeVisible();

    await page.getByRole('button', { name: /Lead Funnel/i }).click();
    await expect(page.locator('main').getByText(/Conversion|Stage|Lead/i).first()).toBeVisible();
  });
});

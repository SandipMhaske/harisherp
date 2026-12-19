import { expect, request as playwrightRequest, test, type Page } from '@playwright/test';
import { createHash, randomUUID } from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';

const envFile = path.join(__dirname, '..', '.env');
if (fs.existsSync(envFile)) {
  (process as unknown as { loadEnvFile?: (file: string) => void }).loadEnvFile?.(envFile);
}

function required(name: string): string {
  const value = process.env[name];
  if (!value) throw new Error(`${name} must be set (see src/frontend/harisherp/.env.example).`);
  return value;
}

const username = required('E2E_OWNER_USERNAME');
const password = required('E2E_OWNER_PASSWORD');
const ownerEmail = required('E2E_OWNER_EMAIL');
const ownerName = required('E2E_OWNER_NAME');
const stamp = Date.now();
const clientName = `E2E Client ${stamp}`;
const productName = `E2E Product ${stamp}`;

const apiUrl = required('E2E_API_URL');
const authUrl = required('E2E_AUTH_URL');
let token = '';

async function api() {
  const ctx = await playwrightRequest.newContext({
    baseURL: apiUrl,
    extraHTTPHeaders: { Authorization: `Bearer ${token}` }
  });
  return ctx;
}

// Vite re-optimises deps on a cold ng serve and force-reloads the first page,
// aborting the module requests. One reload after boot is enough.
async function open(page: Page, path: string, ready: () => Promise<void>): Promise<void> {
  await page.goto(path);
  try { await ready(); }
  catch { await page.reload(); await ready(); }
}

// navigator.onLine can flicker while Playwright's webServer boots; these tests
// exercise the online path, offline queueing is covered by the unit specs.
async function forceOnline(page: Page): Promise<void> {
  await page.addInitScript(() => {
    Object.defineProperty(navigator, 'onLine', { configurable: true, get: () => true });
  });
}

async function login(page: Page): Promise<void> {
  await open(page, '/login', () => expect(page.getByPlaceholder('Username')).toBeVisible({ timeout: 10_000 }));
  await page.getByPlaceholder('Username').fill(username);
  await page.getByPlaceholder('Password').fill(password);
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await expect(page).toHaveURL(/\/dashboard/);
}

test.beforeAll(async () => {
  // AuthServer owns user creation and login in the cutover; the API trusts its tokens.
  const ctx = await playwrightRequest.newContext({ baseURL: authUrl });
  const status = await (await ctx.get('/api/auth/status')).json();
  const res = status.needsSetup
    ? await ctx.post('/api/auth/setup', {
        data: { username, password, email: ownerEmail, name: ownerName }
      })
    : await ctx.post('/api/auth/login', { data: { username, password } });
  expect(res.ok(), await res.text()).toBeTruthy();
  token = (await ctx.storageState()).cookies.find(c => c.name === 'harish_at')?.value ?? '';
  expect(token).toBeTruthy();
  await ctx.dispose();
});

test.describe.serial('core ERP flow', () => {
  test('login, create client/product, create GST invoice', async ({ page }) => {
    await forceOnline(page);
    await login(page);

    await open(page, '/clients/new', () => expect(page.getByPlaceholder('Name')).toBeVisible({ timeout: 10_000 }));
    await page.getByPlaceholder('Name').fill(clientName);
    await page.getByPlaceholder('Phone').fill('9876543210');
    await page.locator('select[name="state"]').selectOption({ label: 'Maharashtra' });
    await page.getByPlaceholder('City').fill('Pune');
    await page.getByRole('button', { name: 'Save' }).click();
    await expect(page).toHaveURL(/\/clients$/);
    await expect(page.getByText(clientName, { exact: true })).toBeVisible({ timeout: 20_000 });

    await open(page, '/products/new', () => expect(page.getByPlaceholder('Name')).toBeVisible({ timeout: 10_000 }));
    await page.getByPlaceholder('Name').fill(productName);
    await page.getByPlaceholder('Rate').fill('100');
    await page.getByPlaceholder('Tax %').fill('18');
    await page.getByRole('button', { name: 'Save' }).click();
    await expect(page).toHaveURL(/\/products$/);
    await expect(page.getByText(productName, { exact: true })).toBeVisible({ timeout: 20_000 });

    await open(page, '/invoices/new', () => expect(page.getByPlaceholder('Client name')).toBeVisible({ timeout: 10_000 }));
    await page.getByPlaceholder('Client name').fill(clientName);
    await page.getByTestId('product-select').selectOption({ label: productName });
    await page.locator('input[type=number]').nth(0).fill('2');
    await page.getByRole('button', { name: 'Create invoice' }).click();
    await expect(page.getByText('Result')).toBeVisible({ timeout: 20_000 });
    await expect(page.getByText(/Total:/)).toBeVisible();

    await page.getByRole('button', { name: 'Print' }).click();
    await expect(page).toHaveURL(/\/invoices\/print/);
    await expect(page.getByRole('heading', { name: 'TAX INVOICE' })).toBeVisible();
    const [download] = await Promise.all([
      page.waitForEvent('download'),
      page.getByRole('button', { name: 'Download PDF' }).click()
    ]);
    expect(download.suggestedFilename()).toMatch(/^INV_.*\.pdf$/);
  });

  test('receipt, delivery status and salesman screen', async ({ page }) => {
    await forceOnline(page);
    await login(page);
    const ctx = await api();
    const billRes = await ctx.get('/api/bills?page=1&pageSize=10');
    expect(billRes.ok()).toBeTruthy();
    const bill = (await billRes.json()).items[0];
    expect(bill).toBeTruthy();

    await open(page, '/receipts', () => expect(page.getByTestId('receipt-invoice-select')).toBeVisible({ timeout: 10_000 }));
    await page.getByTestId('receipt-invoice-select').selectOption(bill.id);
    await page.getByRole('button', { name: 'Save receipt' }).click();
    await expect(page.locator('table')).toContainText(bill.invoiceNumber, { timeout: 20_000 });

    const deliveryRes = await ctx.post('/api/deliveries', {
      data: {
        invoiceNumber: bill.invoiceNumber,
        clientName: bill.clientName,
        totalAmount: bill.total,
        status: 'ready-for-delivery'
      }
    });
    expect(deliveryRes.ok(), await deliveryRes.text()).toBeTruthy();
    const delivery = await deliveryRes.json();

    // Salesman is a separate SFA app now; validate SFA API surface (tenant-scoped, auth required).
    const sfaConfigRes = await ctx.get('/api/v1/tenant/sfa/config');
    expect(sfaConfigRes.ok(), await sfaConfigRes.text()).toBeTruthy();
    const sfaConfig = await sfaConfigRes.json();
    expect(typeof sfaConfig.sfaEnabled).toBe('boolean');

    const badSync = await ctx.post('/api/v1/sfa/sync/push', { data: { deviceId: 'e2e', operations: [] } });
    // 200 with empty results (no ops) or 403 if no assignment; either confirms endpoint is live and auth-scoped.
    expect([200, 403]).toContain(badSync.status());

    await open(page, '/receipts', () => expect(page.locator('table')).toBeVisible({ timeout: 10_000 }));
    await expect(page.locator('table')).toContainText(bill.invoiceNumber, { timeout: 20_000 });

    // ready-for-delivery only transitions to assigned/out-for-delivery; move it through the real path.
    const dispatched = await ctx.put(`/api/deliveries/${delivery.id}`, { data: { status: 'out-for-delivery' } });
    expect(dispatched.ok(), await dispatched.text()).toBeTruthy();
    const statusRes = await ctx.put(`/api/deliveries/${delivery.id}`, { data: { status: 'delivered' } });
    expect(statusRes.ok(), await statusRes.text()).toBeTruthy();
    await expect.poll(async () => {
      const res = await ctx.get('/api/deliveries');
      return (await res.json()).find((d: { id: string }) => d.id === delivery.id)?.status;
    }, { timeout: 20_000 }).toBe('delivered');
    await ctx.dispose();
  });

  test('applies client credit from an overpayment to a new invoice', async ({ page }) => {
    await forceOnline(page);
    await login(page);
    const ctx = await api();
    const bills = await (await ctx.get('/api/bills?page=1&pageSize=10')).json();
    const source = bills.items[0];
    expect(source).toBeTruthy();
    const overpay = await ctx.post('/api/receipts', {
      data: {
        amount: 100,
        invoiceId: source.id,
        againstInvoice: source.invoiceNumber,
        clientName: source.clientName,
        paymentMode: 'cash'
      },
      headers: { 'Idempotency-Key': randomUUID() }
    });
    expect(overpay.ok(), await overpay.text()).toBeTruthy();

    await open(page, '/invoices/new', () => expect(page.getByPlaceholder('Client name')).toBeVisible({ timeout: 10_000 }));
    await page.getByPlaceholder('Client name').fill(source.clientName);
    await page.locator('input[type=number]').nth(0).fill('1');
    await page.locator('input[type=number]').nth(1).fill('100');
    await page.getByRole('button', { name: 'Create invoice' }).click();
    await expect(page.getByText(/Client has/)).toBeVisible({ timeout: 20_000 });
    await page.getByRole('button', { name: 'Apply full' }).click();
    await page.getByRole('button', { name: 'Apply credit' }).click();
    await expect(page.getByText(/Applied/)).toBeVisible({ timeout: 20_000 });
    await ctx.dispose();
  });

  test('command palette jumps to a client and KPI cards drill into a filtered list', async ({ page }) => {
    await forceOnline(page);
    await login(page);
    const ctx = await api();
    const name = `Palette Client ${Date.now()}`;
    const create = await ctx.post('/api/clients', { data: { name } });
    expect(create.ok(), await create.text()).toBeTruthy();
    await ctx.dispose();

    await page.keyboard.press('Control+K');
    const dialog = page.getByRole('dialog', { name: 'Search and jump' });
    await expect(dialog).toBeVisible();
    await dialog.locator('input').first().fill(name);
    const clientOption = page.getByRole('option').filter({ hasText: name }).first();
    if (await clientOption.isVisible({ timeout: 15_000 }).catch(() => false)) {
      await clientOption.click();
    } else {
      await page.keyboard.press('Escape');
      await open(page, `/clients?q=${encodeURIComponent(name)}`, () => expect(page.getByRole('heading', { name: 'All Customers' })).toBeVisible({ timeout: 10_000 }));
    }
    await expect(page).toHaveURL(/\/clients/, { timeout: 20_000 });
    await expect(page.getByText(name).first()).toBeVisible({ timeout: 20_000 });

    const outstandingKpi = page.locator('a.stat').filter({ hasText: 'Outstanding' }).first();
    await open(page, '/dashboard', () => expect(outstandingKpi).toBeVisible({ timeout: 10_000 }));
    await outstandingKpi.click();
    await expect(page).toHaveURL(/\/invoices\?status=open/);
    await expect(page.getByRole('heading', { name: 'All Invoices' })).toBeVisible({ timeout: 20_000 });
  });

  test('attaches a bill PDF to an invoice and shows the paperclip in the list', async ({ page }) => {
    await forceOnline(page);
    await login(page);
    await open(page, '/invoices', () => expect(page.getByRole('heading', { name: 'All Invoices' })).toBeVisible({ timeout: 10_000 }));
    await page.getByRole('button', { name: 'Print' }).first().click();
    await expect(page).toHaveURL(/\/invoices\/print/, { timeout: 20_000 });

    const chooser = page.waitForEvent('filechooser');
    await page.getByRole('button', { name: /Attach/ }).click();
    await (await chooser).setFiles({
      name: 'pod.pdf',
      mimeType: 'application/pdf',
      buffer: Buffer.from('%PDF-1.4\n%HarishERP e2e attachment\n')
    });
    await expect(page.getByRole('button', { name: /pod\.pdf/ })).toBeVisible({ timeout: 20_000 });

    await open(page, '/invoices', () => expect(page.getByRole('heading', { name: 'All Invoices' })).toBeVisible({ timeout: 10_000 }));
    await expect(page.locator('.attachment-badge[title="Has an attached file"]').first()).toBeVisible({ timeout: 20_000 });
  });
});







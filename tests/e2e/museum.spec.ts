import { test, expect, type ConsoleMessage } from '@playwright/test';

/** Şartname: tam 6 assert. Fazlası zaman yakar, azı kapıyı doğrulamaz. */

test('1) ana sayfa yükleniyor ve console.error yok', async ({ page }) => {
  const errors: string[] = [];
  page.on('console', (msg: ConsoleMessage) => {
    if (msg.type() === 'error') errors.push(msg.text());
  });
  page.on('pageerror', (err) => errors.push(`pageerror: ${err.message}`));

  await page.goto('/');
  await expect(page.locator('canvas').first()).toBeVisible({ timeout: 30_000 });
  await page.waitForTimeout(1500);

  expect(errors, `console hataları:\n${errors.join('\n')}`).toEqual([]);
});

test('2) masaüstü görünümünde 3B tuval var', async ({ page }) => {
  await page.goto('/');
  await expect(page.locator('canvas').first()).toBeVisible({ timeout: 30_000 });
  // HUD da 3B yolun göstergesi
  await expect(page.getByTestId('progress')).toContainText('0');
});

test.describe('mobil yol', () => {
  // devices['iPhone 13'] webkit'i zorluyor; burada Chromium'da mobil emülasyonu
  // elle kuruyoruz. `(pointer: coarse)` için hasTouch + isMobile gerekli.
  test.use({ viewport: { width: 390, height: 844 }, hasTouch: true, isMobile: true });

  test('3) mobilde 3B tuval yok, kart listesi var', async ({ page }) => {
    await page.goto('/');
    await expect(page.getByTestId('mobile-gallery')).toBeVisible();
    await expect(page.getByTestId('mobile-card')).toHaveCount(6);
    // 3B sahne hiç mount edilmemeli
    expect(await page.locator('[data-testid="mobile-gallery"] ~ canvas').count()).toBe(0);
  });

  test('4) mobil kart tıklaması paneli açıyor', async ({ page }) => {
    await page.goto('/');
    await page.getByTestId('mobile-card').first().click();
    await expect(page.getByTestId('project-panel')).toBeVisible();
    await expect(page.getByRole('dialog')).toContainText('Cinematic Aviation Portfolio');
  });

  test('5) kapat butonu paneli kapatıyor', async ({ page }) => {
    await page.goto('/');
    await page.getByTestId('mobile-card').first().click();
    await expect(page.getByTestId('project-panel')).toBeVisible();

    await page.getByTestId('panel-close').click();
    await expect(page.getByTestId('project-panel')).toHaveCount(0);
  });
});

test('6) WebGL yoksa 2B galeriye düşüyor, hata ekranı yok', async ({ page }) => {
  await page.addInitScript(() => {
    const original = HTMLCanvasElement.prototype.getContext;
    // Yalnızca WebGL reddediliyor; 2B canvas (kart görselleri) çalışmaya devam etmeli.
    HTMLCanvasElement.prototype.getContext = function (
      this: HTMLCanvasElement,
      type: string,
      ...rest: unknown[]
    ) {
      if (typeof type === 'string' && type.toLowerCase().includes('webgl')) return null;
      // eslint-disable-next-line @typescript-eslint/no-explicit-any
      return (original as any).call(this, type, ...rest);
      // eslint-disable-next-line @typescript-eslint/no-explicit-any
    } as any;
  });

  await page.goto('/');
  await expect(page.getByTestId('mobile-gallery')).toBeVisible();
  await expect(page.getByTestId('mobile-gallery')).toContainText(
    '3B görüntüleme başlatılamadı',
  );
  await expect(page.locator('canvas[data-engine]')).toHaveCount(0);
});

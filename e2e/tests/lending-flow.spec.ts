import { expect, test } from '@playwright/test';
import { login, logout, openItem, snap } from './helpers';

// Usa un item del seed. Si una corrida anterior lo dejó prestado, el test falla en el primer
// expect: hay que correrlo sobre una base de datos recién sembrada (ver README).
const ITEM = 'Manfrotto Tripod';

test('E2E-01 Reserve → Pickup → Return en el navegador (NFR-TEST-002, AC-03/07/08)', async ({ page }) => {
  // Student reserva
  await page.goto('/');
  await expect(page.getByRole('heading', { name: 'Catálogo de equipo' })).toBeVisible();
  await snap(page, 'catalogo-visitante');
  await login(page, 'student1');
  await openItem(page, ITEM);
  await expect(page.getByText('Available', { exact: true })).toBeVisible();
  await snap(page, 'detalle-antes-de-reservar');
  await page.getByRole('button', { name: 'Reservar' }).click();
  await expect(page.getByText(/Reservaste/)).toBeVisible();
  await expect(page.getByText('Unavailable', { exact: true })).toBeVisible();
  await snap(page, 'reservado-por-student1');
  await page.getByRole('link', { name: 'Mis reservas' }).click();
  await page.getByRole('row', { name: new RegExp(ITEM) }).getByRole('button', { name: 'Ver detalle' }).click();
  await expect(page.getByText(/Created → Reserved \(por Student One\)/)).toBeVisible();
  await snap(page, 'mis-reservas-con-historial');
  await logout(page);

  // Staff registra pickup y return
  await login(page, 'staff1');
  await page.getByRole('link', { name: 'Cola de Staff' }).click();
  await page.getByLabel('Filtrar por estado').selectOption('Reserved');
  const row = page.getByRole('row', { name: new RegExp(ITEM) });
  await row.getByRole('button', { name: 'Ver detalle' }).click();
  await snap(page, 'cola-staff-reserved');
  await page.getByRole('button', { name: 'Registrar pickup' }).click();
  await expect(page.getByText(/ahora está CheckedOut/)).toBeVisible();
  await snap(page, 'pickup-registrado');
  await page.getByRole('button', { name: 'Registrar return' }).click();
  await expect(page.getByText(/ahora está Returned/)).toBeVisible();
  await expect(page.getByText(/Returned \(por Desk Staff\)/)).toBeVisible();
  await snap(page, 'return-registrado-historial');

  // El item vuelve a estar disponible
  await openItem(page, ITEM);
  await expect(page.getByText('Available', { exact: true })).toBeVisible();
  await snap(page, 'item-disponible-otra-vez');
});

test('E2E-02 camino negativo: item ocupado no se puede reservar y la sesión cerrada no sirve', async ({ page, request }) => {
  const item = 'Rode NT-USB Microphone';

  await login(page, 'student1');
  await openItem(page, item);
  await page.getByRole('button', { name: 'Reservar' }).click();
  await expect(page.getByText(/Reservaste/)).toBeVisible();
  await logout(page);

  // Otro Student ve el item Unavailable y el botón deshabilitado.
  await login(page, 'student2');
  await openItem(page, item);
  await expect(page.getByText('Unavailable', { exact: true })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Reservar' })).toBeDisabled();
  await snap(page, 'student2-ve-item-ocupado');

  // Aunque alguien llame al API directo, el servidor rechaza (la UI no es la frontera).
  await logout(page);
  const direct = await request.get('/api/reservations/mine');
  expect(direct.status()).toBe(401);

  // Una página protegida manda a login.
  await page.goto('/my-reservations');
  await expect(page.getByRole('heading', { name: 'Iniciar sesión' })).toBeVisible();
  await snap(page, 'pagina-protegida-manda-a-login');
});

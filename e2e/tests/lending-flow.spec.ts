import { expect, test, type Page } from '@playwright/test';
import { login, logout, openItem, snap, cancelReservedViaApi } from './helpers';

/** Fila de la lista de reservas (Mis reservas o Cola de Staff) que corresponde a un item. */
function reservationRow(page: Page, item: string) {
  return page.getByRole('list', { name: 'Reservas' }).getByRole('listitem').filter({ hasText: item });
}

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
  // exact: el aviso de la reserva también trae un enlace "Ver mis reservas".
  await page.getByRole('link', { name: 'Mis reservas', exact: true }).click();
  // La reserva recién hecha es la que está "Reservada" (puede haber otras terminadas del mismo item).
  await reservationRow(page, ITEM).filter({ hasText: 'Reservada' }).getByRole('button', { name: 'Ver detalle' }).click();
  await expect(page.getByText(/Created → Reserved \(por Student One\)/)).toBeVisible();
  await snap(page, 'mis-reservas-con-historial');
  await logout(page);

  // Staff registra pickup y return (después del login Staff aterriza en su cola)
  await login(page, 'staff1');
  await page.getByRole('link', { name: 'Cola de Staff' }).click();
  await page.getByRole('radio', { name: 'Reservadas' }).check();
  // Con el filtro aplicado solo puede haber una reserva activa del item (BR-RES-002).
  await expect(reservationRow(page, ITEM)).toHaveCount(1);
  await reservationRow(page, ITEM).getByRole('button', { name: 'Ver detalle' }).click();
  await snap(page, 'cola-staff-reserved');
  // Las acciones están en la fila y en el detalle; se usan las del detalle (la fila sale del filtro).
  const pane = page.getByRole('complementary', { name: 'Detalle de la reserva' });
  await pane.getByRole('button', { name: 'Registrar pickup' }).click();
  await expect(page.getByText(/ahora está CheckedOut/)).toBeVisible();
  await snap(page, 'pickup-registrado');
  await pane.getByRole('button', { name: 'Registrar return' }).click();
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

  // La prueba deja el item como lo encontró (en DEP-01 automático corre contra producción).
  await cancelReservedViaApi('student1', item);
});

test('E2E-03 Student reserva desde el catálogo y cancela con confirmación (AC-06, FR-RES-003)', async ({ page }) => {
  const item = 'Sony ZV-E10 Camera';

  // Reservar en un clic desde el tile del catálogo.
  await login(page, 'student1');
  await page.goto('/');
  await page.getByLabel('Buscar por nombre').fill(item);
  await page.getByRole('button', { name: 'Buscar' }).click();
  await page.getByRole('button', { name: `Reservar ${item}` }).click();
  await expect(page.getByText(/Reservaste/)).toBeVisible();
  await expect(page.getByText('Tu reserva', { exact: true })).toBeVisible();
  await snap(page, 'reservado-desde-catalogo');

  // Cancelar desde Mis reservas: el primer clic pide confirmación, el segundo cancela.
  await page.getByRole('link', { name: 'Mis reservas', exact: true }).click();
  const row = reservationRow(page, item).filter({ hasText: 'Reservada' });
  await row.getByRole('button', { name: 'Cancelar reserva' }).click();
  await row.getByRole('button', { name: 'Confirmar cancelación' }).click();
  await expect(page.getByText(/ahora está Cancelled/)).toBeVisible();
  await expect(page.getByText(/Cancelled → Cancelled \(por Student One\)/)).toBeVisible();
  await snap(page, 'reserva-cancelada-historial');

  // El item vuelve a estar disponible para cualquiera.
  await openItem(page, item);
  await expect(page.getByText('Available', { exact: true })).toBeVisible();
});

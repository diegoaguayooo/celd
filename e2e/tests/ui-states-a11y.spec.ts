import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Page } from '@playwright/test';
import { credentials, login, openItem, snap } from './helpers';

/**
 * Antes eran pruebas manuales sin ejecutar (MAN-UI-01, MAN-UI-02, MAN-A11Y-01). Ahora corren en cada PR
 * contra la app real (API + PostgreSQL + SPA con CSP). Cada prueba deja los items como los encontró.
 */

/** Cancela desde Mis reservas la reserva activa de un item (deja la BD como estaba). */
async function cancelFromMine(page: Page, item: string) {
  await page.getByRole('link', { name: 'Mis reservas', exact: true }).click();
  const row = page.getByRole('list', { name: 'Reservas' }).getByRole('listitem').filter({ hasText: item }).filter({ hasText: 'Reservada' });
  await row.getByRole('button', { name: 'Cancelar reserva' }).click();
  await row.getByRole('button', { name: 'Confirmar cancelación' }).click();
  await expect(page.getByText(/ahora está Cancelled/)).toBeVisible();
}

test('E2E-04 (MAN-UI-01) estados de carga, vacío y falla como texto, con reintento (FR-ERR-002, FR-CAT-002, AC-01, AC-11)', async ({ page }) => {
  // Falla: el servidor responde 500 al catálogo → mensaje en texto + Reintentar (no se ve como "vacío").
  let failNext = true;
  await page.route('**/api/equipment', (route) =>
    failNext
      ? route.fulfill({ status: 500, contentType: 'application/problem+json', body: JSON.stringify({ type: 'server-error', title: 'x', status: 500 }) })
      : route.continue(),
  );
  await page.goto('/');
  await expect(page.getByRole('alert').getByText('Ocurrió un error en el servidor. No se aplicó ningún cambio.')).toBeVisible();
  await snap(page, 'catalogo-falla-500');

  // Al volver el servidor, Reintentar trae el catálogo.
  failNext = false;
  await page.getByRole('button', { name: 'Reintentar' }).click();
  await expect(page.getByRole('list', { name: 'Equipo' }).getByRole('listitem').first()).toBeVisible();

  // Vacío: una búsqueda sin coincidencias dice que no hay resultados y ofrece limpiar filtros.
  await page.getByLabel('Buscar por nombre').fill('zzz-no-existe');
  await page.getByRole('button', { name: 'Buscar' }).click();
  await expect(page.getByRole('status').getByText('No hay equipo que coincida con tu búsqueda.')).toBeVisible();
  await snap(page, 'catalogo-vacio');
  await page.getByRole('button', { name: 'Limpiar filtros' }).click();
  await expect(page.getByRole('list', { name: 'Equipo' }).getByRole('listitem').first()).toBeVisible();

  // Vacío en Mis reservas: student2 no tiene reservas en una BD recién sembrada... o sí, si corrió antes otra
  // prueba; lo que se exige es que la página cargue sin error y diga algo en texto.
  await login(page, 'student2');
  await page.getByRole('link', { name: 'Mis reservas', exact: true }).click();
  await expect(
    page.getByText('Todavía no tienes reservas.', { exact: false }).or(page.getByRole('list', { name: 'Reservas' })),
  ).toBeVisible();
});

test('E2E-05 (MAN-UI-02) respuesta perdida al reservar: la SPA verifica antes de decir éxito (BR-RES-007, UC-002 E7.1)', async ({ page }) => {
  const item = 'MacBook Air M2 Laptop';
  await login(page, 'student1');
  await openItem(page, item);
  await expect(page.getByText('Available', { exact: true })).toBeVisible();

  // El POST llega al servidor (la reserva SÍ se guarda) pero la respuesta se pierde en la red.
  await page.route('**/api/reservations', async (route) => {
    if (route.request().method() !== 'POST') return route.continue();
    await route.fetch();
    await route.abort('failed');
  });
  await page.getByRole('button', { name: 'Reservar' }).click();

  // No dice "Reservaste…" a ciegas: consulta Mis reservas y confirma con lo que guardó el servidor.
  await expect(page.getByText('La reserva sí quedó hecha.')).toBeVisible();
  await expect(page.getByText('Unavailable', { exact: true })).toBeVisible();
  await snap(page, 'respuesta-perdida-verificada');

  await page.unroute('**/api/reservations');
  await cancelFromMine(page, item);
});

test('A11Y-01 (MAN-A11Y-01) login y reserva solo con teclado; sin violaciones serias de accesibilidad (NFR-USAB-001, AC-11)', async ({ page }) => {
  const item = 'Dell Latitude 5440 Laptop';

  // Revisión automática (axe-core, WCAG 2.1 A/AA) de las pantallas principales.
  const scan = async (name: string) => {
    const result = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa']).analyze();
    const serious = result.violations.filter((v) => v.impact === 'serious' || v.impact === 'critical');
    expect(serious.map((v) => `${name}: ${v.id} (${v.nodes.length})`), `violaciones serias en ${name}`).toEqual([]);
  };

  // Sin animaciones de entrada: si no, axe mide colores a media opacidad (falsos positivos de contraste).
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.goto('/login');
  await scan('login');

  // Login solo con teclado: el usuario ya tiene el foco (autoFocus); Tab a la contraseña y Enter.
  const { password } = credentials('student1');
  await expect(page.getByLabel('Usuario')).toBeFocused();
  await page.keyboard.type('student1');
  await page.keyboard.press('Tab');
  await expect(page.getByLabel('Contraseña')).toBeFocused();
  await page.keyboard.type(password);
  await page.keyboard.press('Enter');
  await expect(page.getByRole('button', { name: 'Cerrar sesión' })).toBeVisible();
  await scan('catálogo');

  // Llegar con Tab al botón "Reservar <item>" y activarlo con Enter.
  await page.getByLabel('Buscar por nombre').fill(item);
  await page.keyboard.press('Enter');
  const reserve = page.getByRole('button', { name: `Reservar ${item}` });
  await expect(reserve).toBeVisible();
  await page.getByLabel('Buscar por nombre').focus();
  for (let i = 0; i < 40 && !(await reserve.evaluate((el) => el === document.activeElement)); i++) {
    await page.keyboard.press('Tab');
  }
  await expect(reserve).toBeFocused();
  await page.keyboard.press('Enter');
  await expect(page.getByText(/Reservaste/)).toBeVisible();

  // El estado se dice con texto, no solo con color.
  await expect(page.getByText('Tu reserva', { exact: true })).toBeVisible();
  await page.getByRole('link', { name: 'Mis reservas', exact: true }).click();
  await scan('mis reservas');
  await snap(page, 'reserva-con-teclado');

  await cancelFromMine(page, item);
});

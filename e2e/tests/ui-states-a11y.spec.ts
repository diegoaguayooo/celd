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

test('A11Y-02 modo accesible: botón arriba a la derecha, se guarda, y pasa WCAG AAA de contraste y reflow a 320px (NFR-USAB-001, AC-11)', async ({ page }) => {
  test.setTimeout(60_000);
  // Todas las reglas automáticas de axe: WCAG 2.0/2.1/2.2 A y AA, AAA (contraste 7:1) y buenas prácticas.
  const scan = async (name: string) => {
    const result = await new AxeBuilder({ page })
      .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa', 'wcag2aaa', 'best-practice'])
      .analyze();
    expect(result.violations.map((v) => `${name}: ${v.id} (${v.nodes.length})`), `violaciones en ${name} con el modo accesible`).toEqual([]);
  };
  const html = page.locator('html');

  await page.goto('/');
  const toggle = page.getByRole('banner').getByRole('button', { name: /^Accesibilidad/ });
  // Está en la esquina superior derecha: es lo último de la barra.
  const [box, viewport] = [await toggle.boundingBox(), page.viewportSize()!];
  expect(box!.x + box!.width).toBeGreaterThan(viewport.width - 80);
  expect(box!.y).toBeLessThan(60);

  // Se abre con teclado, el panel es una región con nombre y el modo se activa con un solo switch.
  await toggle.focus();
  await page.keyboard.press('Enter');
  await expect(toggle).toHaveAttribute('aria-expanded', 'true');
  const panel = page.getByRole('region', { name: 'Accesibilidad' });
  await expect(panel).toBeVisible();
  const main = panel.getByRole('switch', { name: /^Modo accesible/ });
  await main.focus();
  await page.keyboard.press('Space');
  await expect(main).toBeChecked();
  for (const attr of ['data-a11y-contrast', 'data-a11y-motion', 'data-a11y-spacing', 'data-a11y-targets']) {
    await expect(html).toHaveAttribute(attr, '');
  }
  await expect(html).toHaveAttribute('data-a11y-text', 'large');
  await expect(panel.getByRole('status')).toHaveText(/Modo accesible activado/);
  await snap(page, 'modo-accesible-panel');

  // Escape cierra el panel y devuelve el foco al botón.
  await page.keyboard.press('Escape');
  await expect(panel).toBeHidden();
  await expect(toggle).toBeFocused();
  await expect(toggle).toHaveAccessibleName(/modo accesible activado/);

  // Se guarda en el navegador: al recargar sigue activo, sin tener que abrir el panel.
  await page.reload();
  await expect(html).toHaveAttribute('data-a11y-contrast', '');
  await expect(page.getByRole('list', { name: 'Equipo' }).getByRole('listitem').first()).toBeVisible();
  await scan('catálogo');
  await snap(page, 'modo-accesible-catalogo');

  await page.goto('/login');
  await scan('login');
  await login(page, 'student1');
  await openItem(page, 'Sony ZV-E10 Camera');
  await scan('detalle');
  await page.getByRole('link', { name: 'Mis reservas', exact: true }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Mis reservas' })).toBeVisible();
  await scan('mis reservas');

  // Texto muy grande (150 %) en un teléfono de 320px: nada se sale de la pantalla (WCAG 1.4.10).
  await toggle.click();
  const xlarge = panel.getByRole('radio', { name: 'Muy grande' });
  await xlarge.focus();
  await page.keyboard.press('Space');
  await expect(xlarge).toBeChecked();
  await page.keyboard.press('Escape');
  await page.setViewportSize({ width: 320, height: 720 });
  for (const path of ['/', '/my-reservations', '/login']) {
    await page.goto(path);
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
    const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
    expect(overflow, `desborde horizontal en ${path} a 320px con texto muy grande`).toBeLessThanOrEqual(0);
  }
  await snap(page, 'modo-accesible-320px');

  // Restablecer quita todos los ajustes.
  await page.setViewportSize({ width: 1280, height: 720 });
  await toggle.click();
  await panel.getByRole('button', { name: 'Restablecer' }).click();
  for (const attr of ['data-a11y-contrast', 'data-a11y-motion', 'data-a11y-text', 'data-a11y-spacing', 'data-a11y-targets']) {
    await expect(html).not.toHaveAttribute(attr);
  }
});

test('A11Y-03 sin el modo: reflow a 320px y la barra superior no se encima (NFR-USAB-001)', async ({ page }) => {
  await login(page, 'student1');
  await page.setViewportSize({ width: 320, height: 720 });
  for (const path of ['/', '/my-reservations', '/login']) {
    await page.goto(path);
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
    const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
    expect(overflow, `desborde horizontal en ${path} a 320px`).toBeLessThanOrEqual(0);
  }
  // La navegación no se encima con la sesión ni con el botón de accesibilidad.
  await page.goto('/my-reservations');
  const nav = await page.getByRole('navigation', { name: 'Principal' }).boundingBox();
  const toggle = await page.getByRole('button', { name: /^Accesibilidad/ }).boundingBox();
  expect(nav!.y >= toggle!.y + toggle!.height || nav!.x + nav!.width <= toggle!.x).toBe(true);
});

for (const pressSearch of [true, false]) {
  test(`E2E-06 búsqueda en vivo atrasada no deshace el clic al detalle (${pressSearch ? 'con' : 'sin'} Buscar) (H6-13, NFR-TEST-002)`, async ({ page }) => {
    // H6-13: en un runner lento, el temporizador de la búsqueda en vivo (250 ms) vencía DESPUÉS del clic en un
    // item y su setSearchParams con datos viejos reemplazaba la navegación al detalle. Aquí se reproduce sin
    // depender de la suerte: los temporizadores de 250 ms no corren solos y se disparan justo después de la
    // navegación del clic (dentro de la View Transition), que es la ventana exacta del fallo.
    await page.addInitScript(() => {
      const pending = new Map<number, () => void>();
      const setT = window.setTimeout.bind(window);
      const clearT = window.clearTimeout.bind(window);
      (window as unknown as { setTimeout: unknown }).setTimeout = (fn: () => void, ms?: number, ...args: unknown[]) => {
        if (ms === 250) {
          const id = setT(() => undefined, 1e9);
          pending.set(id, fn);
          return id;
        }
        return setT(fn, ms, ...args);
      };
      (window as unknown as { clearTimeout: unknown }).clearTimeout = (id: number) => {
        pending.delete(id);
        clearT(id);
      };
      const start = document.startViewTransition?.bind(document);
      if (start) {
        (document as unknown as { startViewTransition: unknown }).startViewTransition = (cb: () => void) =>
          start(() => {
            cb();
            for (const [id, fn] of [...pending]) {
              pending.delete(id);
              fn();
            }
          });
      }
    });

    // Sin Buscar la lista no se filtra (el temporizador está retenido): se usa un item de la página 1.
    const name = pressSearch ? 'Rode NT-USB Microphone' : 'Canon EOS R50 Camera';
    await page.goto('/');
    await page.getByLabel('Buscar por nombre').fill(name);
    const results = page.getByRole('list', { name: 'Equipo' }).getByRole('listitem');
    if (pressSearch) {
      await page.getByRole('button', { name: 'Buscar' }).click();
      await expect(results).toHaveCount(1);
    }
    await results.getByRole('link', { name }).click();
    await expect(page).toHaveURL(/\/equipment\//);
    await expect(page.getByRole('heading', { level: 1, name })).toBeVisible();
  });
}

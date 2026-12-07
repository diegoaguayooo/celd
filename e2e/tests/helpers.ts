import { expect, request, test, type Page } from '@playwright/test';

/** Credenciales demo por variables de entorno: nunca en el repo (SRS §2.3). */
export function credentials(user: 'student1' | 'student2' | 'staff1') {
  const key = { student1: 'CELD_STUDENT1_PASSWORD', student2: 'CELD_STUDENT2_PASSWORD', staff1: 'CELD_STAFF_PASSWORD' }[user];
  const password = process.env[key];
  if (!password) throw new Error(`Falta la variable de entorno ${key}`);
  return { user, password };
}

export async function login(page: Page, user: 'student1' | 'student2' | 'staff1') {
  const { password } = credentials(user);
  await page.goto('/login');
  await page.getByLabel('Usuario').fill(user);
  await page.getByLabel('Contraseña').fill(password);
  await page.getByRole('button', { name: 'Entrar' }).click();
  await expect(page.getByRole('button', { name: 'Cerrar sesión' })).toBeVisible();
}

export async function logout(page: Page) {
  await page.getByRole('button', { name: 'Cerrar sesión' }).click();
  await expect(page.getByRole('link', { name: 'Iniciar sesión' })).toBeVisible();
}

/** Busca un item Available por nombre y abre su detalle. */
export async function openItem(page: Page, name: string) {
  await page.goto('/');
  await page.getByLabel('Buscar por nombre').fill(name);
  await page.getByRole('button', { name: 'Buscar' }).click();
  // H6-10: esperar a que la lista ya sea el resultado de la búsqueda. Si se hace clic mientras React
  // reemplaza la lista, el clic cae en una tarjeta que desaparece y no navega (falló así en main, cefa773).
  const results = page.getByRole('list', { name: 'Equipo' }).getByRole('listitem');
  await expect(results).toHaveCount(1);
  await results.getByRole('link', { name }).click();
  await expect(page.getByRole('heading', { level: 1, name })).toBeVisible();
}

let shot = 0;

/** Captura de pantalla de un paso: queda en test-results/screens y adjunta al reporte HTML. */
export async function snap(page: Page, name: string) {
  shot += 1;
  const file = `test-results/screens/${String(shot).padStart(2, '0')}-${name}.png`;
  const body = await page.screenshot({ path: file, fullPage: true });
  await test.info().attach(name, { body, contentType: 'image/png' });
}

/**
 * Deja el sistema como estaba: cancela, como su dueño y por el API, las reservas Reserved de un item que dejó
 * una prueba. Solo toca ese item, así que en producción (DEP-01 automático) no cancela reservas de otras personas.
 */
export async function cancelReservedViaApi(user: 'student1' | 'student2', equipmentName: string) {
  const { password } = credentials(user);
  const api = await request.newContext({ baseURL: test.info().project.use.baseURL });
  try {
    const csrf = async () => ((await (await api.get('/api/auth/csrf')).json()) as { token: string }).token;
    const login = await api.post('/api/auth/login', { data: { userName: user, password }, headers: { 'X-CSRF-TOKEN': await csrf() } });
    expect(login.ok()).toBeTruthy();
    const token = await csrf();
    const mine = (await (await api.get('/api/reservations/mine')).json()) as { id: string; equipmentName: string; status: string }[];
    for (const r of mine.filter((m) => m.equipmentName === equipmentName && m.status === 'Reserved')) {
      expect((await api.post(`/api/reservations/${r.id}/cancel`, { headers: { 'X-CSRF-TOKEN': token } })).ok()).toBeTruthy();
    }
  } finally {
    await api.dispose();
  }
}

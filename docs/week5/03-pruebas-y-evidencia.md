# Pruebas y evidencia (Day 5)

**Grupo 1** · Profile A · Rama `week5/day5-hardening` · Regla: solo cuenta lo **ejecutado**, con revisión (SHA) y entorno. Lo que no corrió dice "No ejecutado".

## 1. Pruebas nuevas o cambiadas en el Day 5

| Test ID | Archivo | Qué verifica | Requisitos / AC |
|---|---|---|---|
| UT-LIFE-02 | `tests/…/Unit/ReservationTransitionsTests.cs` | `Apply`: las 3 transiciones legales cambian el estado y arman el evento correcto (actor, hora, tipo); toda combinación ilegal devuelve `null` y no toca la reserva; `CreatedEvent` | BR-RES-003, BR-RES-004, DR-004 · AC-09 |
| IT-OPS-01 | `Integration/OperationsTests.cs` | `/api/health` = Healthy con la BD; `/api/version` responde | NFR-DEP-001 · AC-15 (apoyo) |
| IT-SEC-02 | `Integration/OperationsTests.cs` | Cabeceras de seguridad y `Cache-Control: no-store` en 200, 404 y 401 | NFR-SEC-002 |
| IT-SEC-03 | `Integration/OperationsTests.cs` | Body de 100 KB → 413 `validation`, no 500 | FR-ERR-001 |
| IT-DATA-03 | `Integration/OperationsTests.cs` | BD creada antes de ADR-003 → el API la adopta (InitialCreate registrada), conserva los datos y crea los usuarios que faltan | DR-005, NFR-REL-002 |
| PERF-01 (in-process) | `Integration/PerformanceTests.cs` | 50 items, 100 reservas históricas con historial; 5 endpoints; 3 de calentamiento + 20 medidas; máx. < 2 s | NFR-PERF-001 · AC-16 |
| PERF-01 (HTTP) | `scripts/perf-check.sh` | Lo mismo por HTTP real contra la app corriendo | NFR-PERF-001 · AC-16 |
| E2E-03 | `e2e/tests/lending-flow.spec.ts` | Reservar en un clic desde el catálogo; cancelar en Mis reservas con confirmación; historial `Cancelled → Cancelled`; el item vuelve a Available | FR-RES-001, FR-RES-003, BR-RES-005 · AC-06 |
| E2E-01 (ajuste) | mismo archivo | Espera a que el filtro "Reservadas" deje una sola fila del item antes de abrirla | AC-07, AC-08 |

## 2a. Regresión en CI (1 dic 2026)

[run 46542723506](https://github.com/diegoaguayooo/celd/actions/runs/46542723506) del PR #6, commit `89f9c19` (GitHub prueba el merge con `main`: `b5e526d`, que es el nombre de los artefactos).

| Job | Resultado |
|---|---|
| API: restore, gate de vulnerabilidades, gate de migraciones, build, **138 / 138** pruebas (unit + integración con PostgreSQL 16) | Pass |
| SPA: `npm audit`, typecheck, Vitest (18), build | Pass |
| E2E-01, E2E-02, E2E-03 en Chromium (API + PostgreSQL + SPA con CSP) + PERF-01 por HTTP | Pass |
| Imagen Docker (usuario sin root, SHA adentro) | Pass |
| `run-local.sh` (Docker y PostgreSQL instalado) y `run-local.ps1` (Windows) | Pass |

PERF-01 en CI (in-process, Testcontainers): máx. 6.2 / 10.4 / 12.7 / 20.1 / 14.8 ms. Por HTTP: máx. 1.9 / 3.0 / 10.3 / 10.9 / 7.2 ms. Todo muy por debajo de 2000 ms.

**Corridas anteriores del mismo PR (fallas reales, H5-13):** [46541918700](https://github.com/diegoaguayooo/celd/actions/runs/46541918700): el gate de migraciones no tenía cadena de conexión en el runner. [46542271566](https://github.com/diegoaguayooo/celd/actions/runs/46542271566): 136/138, IT-SEC-03 (el TestServer no aplica el límite de Kestrel) e IT-DATA-03 (simulación de BD vieja con el modelo actual). Las dos se corrigieron en `0eacf23` y `89f9c19`.

## 2. Regresión ejecutada en local (30 nov 2026)

**Entorno:** MacBook (macOS, Apple Silicon), .NET SDK 8.0.427, Node 24.20, PostgreSQL 16.15 (Homebrew), Chromium de Playwright 1.65. Docker **no** está instalado en esta máquina, así que las pruebas de integración del API (Testcontainers) **no corrieron en local**: su evidencia es el run de CI del PR (ver `docs/rtm.md`).

| Qué | Revisión | Resultado |
|---|---|---|
| Unit tests del API (`--filter Unit`): UT-LIFE-01 + UT-LIFE-02 | `79f4f6e` (clon limpio) | **105 / 105 pasaron** |
| `dotnet ef migrations has-pending-model-changes` | `79f4f6e` (clon limpio) | Sin cambios pendientes |
| `dotnet list package --vulnerable --include-transitive` | `7358571` | Sin paquetes vulnerables (antes: 4 avisos High, H5-01) |
| SPA: `npm audit`, typecheck, Vitest, build | `79f4f6e` (clon limpio) | 0 vulnerabilidades · typecheck OK · **16 / 16** · build OK |
| E2E: `npm audit`, typecheck de los specs | `79f4f6e` (clon limpio) | 0 vulnerabilidades · OK |
| E2E-01, E2E-02, E2E-03 contra el build de producción con CSP (`vite preview`) + API + PostgreSQL local | `1a56681` + ajuste de E2E-03 (mismo contenido que `79f4f6e`) | **3 / 3 pasaron** |
| E2E-01 y E2E-02 contra el servidor de desarrollo (React en StrictMode) | igual | 2 / 2 pasaron |
| Migraciones sobre una BD vieja (13 reservas, sin historial) | `7358571` | InitialCreate registrada como baseline; 13 reservas intactas |
| Migraciones sobre una BD vacía | `7358571` | InitialCreate aplicada; índice parcial creado; seed OK |
| `/api/health`, `/api/version`, cabeceras, 413 por `curl` | `7358571` | Healthy · `{"sha":"dev"}` en local · cabeceras presentes en 200 y 404 · 413 `validation` |
| **PERF-01 por HTTP** (`scripts/perf-check.sh`) | `650b26b` | **Cumple** (tabla abajo) |

### PERF-01 local (AC-16)

Condiciones: 50 items, 115 reservas (114 terminadas), 328 eventos de historial; API en Release (`dotnet run`), PostgreSQL 16 local; 3 peticiones de calentamiento y 20 medidas por endpoint con `curl`; 30 nov 2026 17:47 UTC; commit `650b26b`.

| Endpoint | Sesión | p50 (ms) | p95 (ms) | máx (ms) | ≤ 2000 ms |
|---|---|---|---|---|---|
| `GET /api/equipment` | visitante | 1.4 | 1.7 | 2.0 | Sí |
| `GET /api/equipment?search=item&category=Camera` | visitante | 1.2 | 1.5 | 1.5 | Sí |
| `GET /api/reservations/mine` | student1 | 4.0 | 5.0 | 7.4 | Sí |
| `GET /api/staff/reservations` | staff1 | 5.0 | 5.3 | 5.3 | Sí |
| `GET /api/staff/reservations?status=Returned` | staff1 | 4.5 | 4.9 | 5.1 | Sí |

**Límites de esta medición:** un solo cliente a la vez (no es prueba de carga), BD y API en la misma máquina, sin latencia de red. El requisito pide exactamente esto (petición normal después del calentamiento), pero no dice nada de concurrencia de usuarios.

## AC-13: prueba de documentación desde un clon limpio (DOC-01)

**Quién debe hacerlo:** un miembro del equipo que **no** escribió el código (Fernando o Diego), en su máquina, solo con el README. Lo que hizo Claude abajo es un **ensayo**: sirvió para encontrar y corregir dos fallas del script (H5-07, H5-08), pero **no cuenta como AC-13** porque no lo hizo otra persona.

### Checklist para el revisor

| # | Paso (README) | Resultado esperado | ✓ / ✗ y nota |
|---|---|---|---|
| 1 | `git clone https://github.com/diegoaguayooo/celd.git && cd celd && git rev-parse HEAD` | Anotar el SHA | |
| 2 | Revisar requisitos (README §4) | .NET SDK 8, Node ≥ 20.19, PostgreSQL 16 o Docker | |
| 3 | README §1: `scripts/run-local.sh` (o `correr-celd.cmd`) | Abre la web; muestra las contraseñas demo | |
| 4 | Entrar como `student1`, reservar; como `staff1`, pickup y return | Funciona sin leer el código | |
| 5 | README §7: `dotnet tool restore && dotnet build Celd.sln -c Release` | Build succeeded | |
| 6 | README §8: pruebas del API (con Docker) | Todas pasan | |
| 7 | README §8: SPA (`npm ci && npm run typecheck && npm test && npm run build`) | Todo OK | |
| 8 | README §8: E2E | 3 / 3 | |
| 9 | Anotar todo lo que **no** estaba claro o fallaba | Se corrige el README en el mismo PR | |

### DOC-01 por Fernando (1 dic 2026, clon limpio de `ab5facb`)

| Campo | Valor |
|---|---|
| Quién | **Fernando Colombo** (no escribió el backend), en su máquina, solo con el README |
| Commit | `ab5facb` (`main` después del merge del PR #10) |
| Resultado | **Pass**: siguió el README y todo funcionó como se esperaba (reportado por el equipo; el detalle por paso de la tabla de arriba no se registró) |
| Lo que no estaba claro | Las credenciales que genera el repo (`scripts/run-local`) **son distintas** a las de producción, y el README no lo decía → **H6-08**, corregido en README §1 y `docs/correr-local.md` |

### Ensayo de Claude (30 nov 2026, clon limpio de `79f4f6e` en una carpeta nueva)

| Paso | Resultado |
|---|---|
| `scripts/run-local.sh --smoke-test --no-docker` | **Falló** dos veces: socket Unix con ruta demasiado larga (H5-07) y `LC_ALL` ausente (H5-08). Corregido en `650b26b`; después: **SMOKE TEST OK** en 8 s (BD, API, web, login de student1 y staff1 por el proxy, catálogo con 8 items) |
| `dotnet tool restore`, `dotnet build`, unit tests, gate de migraciones | OK (105 / 105) |
| SPA y E2E (`npm ci`, typecheck, Vitest, build, `tsc` de los specs) | OK |
| Pruebas de integración del API | **No ejecutado** (la máquina no tiene Docker) |

## AC-14: demostración de un check que falla

**Qué hay que mostrar:** CI construye y prueba; un check obligatorio **falla** con un defecto puesto a propósito; y **vuelve a verde** cuando se corrige.

### Procedimiento (repetible en vivo para el Day 6)

```bash
git switch -c demo/ac-14-falla-deliberada origin/main
# Defecto deliberado: permitir que Staff cancele (rompe BR-RES-003 y UT-LIFE-01)
sed -i.bak 's/(ReservationStatus.Cancelled, Roles.Student, "Cancelled")/(ReservationStatus.Cancelled, Roles.Staff, "Cancelled")/' \
  server/Celd.Api/Domain/ReservationTransitions.cs && rm server/Celd.Api/Domain/ReservationTransitions.cs.bak
git commit -am "DEMO AC-14: defecto deliberado (Staff puede cancelar) — NO MERGEAR"
git push -u origin demo/ac-14-falla-deliberada
gh pr create --draft --title "DEMO AC-14 (no mergear)" --body "Demostración de un check que falla y se corrige."
# → el job "API (.NET 8) + pruebas…" queda en ROJO (UT-LIFE-01, IT-RES-05/06/08)
git revert --no-edit HEAD && git push
# → el mismo job vuelve a VERDE. Cerrar el PR y borrar la rama.
```

### Evidencia (ejecutada el 1 dic 2026, PR #7, cerrado sin mergear)

| Corrida | SHA | Resultado esperado | Resultado observado |
|---|---|---|---|
| Base verde (`main` después de mergear el PR #6) | `a5153c7` | Verde | Verde (push a `main`) |
| Con el defecto deliberado (Staff puede cancelar) | `a95bd86` | Job del API en rojo; lo que depende de él no corre | **Rojo**: [run 46554342336](https://github.com/diegoaguayooo/celd/actions/runs/46554342336), **8 de 138** pruebas fallan (UT-LIFE-01 ×2, UT-LIFE-02, IT-RES-05, IT-RES-08, IT-RES-10, IT-DATA-02, PERF-01); E2E, imagen y scripts no corren |
| Después del `git revert` | `418f20b` | Verde | **Verde**: [run 46555418421](https://github.com/diegoaguayooo/celd/actions/runs/46555418421), todos los jobs |

El defecto lo detectan pruebas de tres capas distintas (unit de la tabla de transiciones, integración HTTP + PostgreSQL y la prueba de rendimiento, cuyo seed usa la misma regla).

Antecedente real (no deliberado): el run [42524265799](https://github.com/diegoaguayooo/celd/actions/runs/42524265799) (`42e78c6`) falló con 20 pruebas y el arreglo `a5da6fd` lo puso en verde (H-10 de Week 2). Muestra que CI detecta fallas, pero AC-14 pide la falla **deliberada**.

## DEP-01: verificación del despliegue en producción (AC-15)

**Destino:** https://celd-grupo1.vercel.app (Vercel `celd-grupo1`, `iad1`; Supabase `celd-grupo1`, `us-east-1`). **Commit desplegado:** `d6dcc1285f3130827d574c604f794034b98bc6fa` (`GET /api/version`). **Fecha:** 30 nov 2026, 18:24–18:27 UTC. **Ejecutó:** Claude desde la laptop de Luis (Playwright 1.65 + `curl`). **Testigo humano:** pendiente.

| # (operaciones §4) | Verificación | Resultado observado |
|---|---|---|
| 1 | `/api/version` | `{"sha":"d6dcc12…","environment":"Production"}` |
| 2 | `/api/health` | `{"status":"Healthy"}` |
| 3 | SPA en producción, rutas profundas, cabeceras | 200 en `/` y `/my-reservations`; CSP, `X-Frame-Options: DENY`, HSTS presentes |
| 4–6 | **E2E-01** (Reserve → Pickup → Return), **E2E-02** (item ocupado, sesión cerrada → 401, página protegida → login), **E2E-03** (cancelar) con `CELD_BASE_URL` = producción | **3 / 3 pasaron** (40 s). 12 capturas en [`evidencia-dep01/`](evidencia-dep01/) |
| 7 | Persistencia: redeploy forzado (containers nuevos) y volver a leer una reserva | La reserva de Manfrotto Tripod siguió `Returned` con su historial Created → PickedUp → Returned, actores Student One / Desk Staff |
| 8 | Cookie de sesión | `celd.auth; secure; samesite=lax; httponly` |
| — | Carga en paralelo (no es requisito; detectó H5-09/H5-10) | Arranque en frío: 20 / 20 · 40 peticiones autenticadas en paralelo: 40 / 40 |

**Re-verificación en el commit actual (1 dic 2026, 00:23–00:25 UTC):** se desplegó `8ffcbe8573b9ae723156c77367d08169ca4d91c9` (cabeza del PR #6, CI en verde en [run 46542723506](https://github.com/diegoaguayooo/celd/actions/runs/46542723506) sobre `89f9c19`; lo que cambió después es solo documentación). Resultados: `/api/version` = `8ffcbe8…`, Healthy; arranque en frío 20 / 20; 40 / 40 autenticadas en paralelo; body de 100 KB → **413 `validation`** (antes de este commit, producción no tenía el chequeo por `Content-Length`); cookie `secure; samesite=lax; httponly`; la reserva de la primera verificación siguió `Returned` con su historial; **E2E-01/02/03: 3 / 3**. Al terminar, 8 items y los 8 Available.

**Release del Day 6 (1 dic 2026, 02:07–02:09 UTC):** `ba4e951e230b087db580ed58845d5f97452810a2` = merge del PR #8 en `main`; CI del push a `main` en verde ([run 46558414740](https://github.com/diegoaguayooo/celd/actions/runs/46558414740), imagen `celd-api:ba4e951…` publicada en GHCR). Resultados: `/api/version` = `ba4e951…`, Healthy; arranque en frío 20 / 20; body de 100 KB → 413; cookie `secure; samesite=lax; httponly`; 40 / 40 autenticadas en paralelo; la reserva de la primera verificación siguió `Returned` con su historial; **E2E-01…05 y A11Y-01 contra producción: 6 / 6** (incluye teclado + axe-core sobre el sitio real). Al terminar, 8 items y los 8 Available.

**Release de cierre del Day 6 (1 dic 2026, 16:38–16:45 UTC):** `fbcf4cc848efe2b9de0d25e4ed409697cc1b6cd1` = merge del PR #12 en `main`; CI de `main` en verde ([run 46693183844](https://github.com/diegoaguayooo/celd/actions/runs/46693183844), 139 / 139 pruebas del API). Antes, el merge del PR #11 (`cefa773`) **no se desplegó** porque E2E-02 falló en `main` ([run 46689048766](https://github.com/diegoaguayooo/celd/actions/runs/46689048766), H6-10). Este release cambia las contraseñas demo de producción (H6-09) con `Seed__ResetPasswords`. Resultados: `/api/version` = `fbcf4cc…`, Healthy; login con las contraseñas **nuevas: 200** en `student1`, `student2` y `staff1`, y con las **viejas: 401** en las tres; cookie `secure; samesite=lax; httponly`; las 7 reservas `Returned` de releases anteriores siguen ahí (persistencia); **E2E-01…05 y A11Y-01 contra producción: 6 / 6** (16:42–16:43 UTC). E2E-02 deja una reserva activa de student1 (Rode NT-USB Microphone); se canceló al terminar y quedaron 8 items y los 8 Available. Después se puso `Seed__ResetPasswords=false`.

**Release `c328c9f` (2 dic 2026, 23:16–23:20 UTC):** `c328c9f0452a4905299cc41887020e1db8718e69` = merge del PR #17 en `main`; CI de `main` en verde ([run 46992248838](https://github.com/diegoaguayooo/celd/actions/runs/46992248838): 140 / 140 API, 24 / 24 Vitest, E2E 8 / 8). Trae el modo accesible y la paleta navy (PR #15), la revisión final (PR #16) y el Student opcional `bruckman` (PR #17). Antes se agregó `Seed__BruckmanPassword` en Vercel (production) sin imprimir el valor; se desplegó con la CLI (23:16:29–23:17:05 UTC). Resultados: `/api/version` = `c328c9f…`, Healthy; login **200** con `student1`, `student2`, `staff1` y `bruckman`, cookie `secure; httponly; samesite`; `bruckman` tiene rol **Student**, recibe **403** en `/api/staff/reservations` y **401** con una contraseña incorrecta; las **7 reservas `Returned`** y las 29 `Cancelled` siguen después del redeploy (persistencia); **E2E-01…05 y A11Y-01…03 contra producción: 8 / 8** (23:17:35–23:18:48 UTC). E2E-02 dejó una reserva activa de student1 (Rode NT-USB Microphone); se canceló como su dueño y quedaron los 8 items Available (8 Returned, 33 Cancelled). **Cambio de contraseña de `bruckman` (23:30–23:32 UTC, mismo SHA):** a pedido del equipo, la contraseña pasó a 5 palabras de programación de `scripts/palabras-programacion.txt` (256 palabras) + 2 dígitos, ≈ 46.6 bits, generada al azar y guardada solo en `.local/`. Se actualizó `Seed__BruckmanPassword` con `Seed__ResetPasswords=true` y se redesplegó **el mismo `c328c9f`** desde un checkout limpio; después `Seed__ResetPasswords` volvió a `false`. Resultado: `/api/version` = `c328c9f`, nueva **200** (rol Student, Staff 403), vieja **401**; `student1`, `student2` y `staff1` siguen en 200; reservas intactas (8 Returned, 33 Cancelled).

**Release `de8b944` (3 dic 2026, 00:13–00:17 UTC; 2 dic en hora de PR):** `de8b94441926a04afe393ec8d1c271564e6c5c7b` = merge del PR #18 en `main`; CI de `main` en verde ([run 47000714319](https://github.com/diegoaguayooo/celd/actions/runs/47000714319): 140 / 140 API, 24 / 24 Vitest, E2E 10 / 10). Trae la corrección de H6-13 (la búsqueda en vivo atrasada deshacía el clic al detalle) y E2E-06. Se desplegó con la CLI desde un checkout limpio (00:13:56–00:14:20 UTC). Resultados: `/api/version` = `de8b944…`, Healthy; login **200** con `student1`, `student2`, `staff1` y `bruckman`, cookie `secure; httponly; samesite`; `bruckman` Student con 403 en Staff; las **8 reservas `Returned`** y las 33 `Cancelled` siguen después del redeploy (persistencia); **E2E-01…06 y A11Y-01…03 contra producción: 10 / 10** (00:14:41–00:15:57 UTC). E2E-02 dejó una reserva activa de student1 (Rode NT-USB Microphone); se canceló como su dueño y quedaron los 8 items Available (9 Returned, 37 Cancelled).

**Release final del Day 7 `7f44340` (7 dic 2026, 01:43–01:51 UTC; 6 dic en hora de PR):** `7f44340d256fcdbdadf794d1d105f524100dbfc1` = merge del PR #20 en `main`; CI de `main` en verde ([run 47730334470](https://github.com/diegoaguayooo/celd/actions/runs/47730334470): 147 / 147 API con PostgreSQL real, 25 / 25 Vitest, E2E 10 / 10, imagen Docker y scripts `run-local` en Linux y Windows). Trae el hardening de ADR-004 (login sin diferencia de tiempos, límites de intentos, sesión de 8 h, fail fast con contraseñas débiles, CORP/COOP), CR-01 apagado y la documentación del Day 7. Se desplegó con la CLI desde un checkout limpio (01:43:26–01:46:16 UTC). Resultados:
- `/api/version` = `7f44340…`, Healthy. El API arrancó, así que ninguna contraseña demo configurada es débil (fail fast).
- Cabeceras nuevas presentes: `Cross-Origin-Resource-Policy` y `Cross-Origin-Opener-Policy: same-origin`, además de HSTS, `nosniff` y `no-store`.
- Login **200** con `student1`, `student2`, `staff1` y `bruckman`, cookie `secure`; `bruckman` Student con **403** en Staff; contraseña incorrecta **401**.
- Persistencia: las **9 reservas `Returned`** y las 37 `Cancelled` del release anterior siguen después del redeploy.
- **E2E-01…06 y A11Y-01…03 contra producción: 10 / 10** (01:48:52–01:50:08 UTC). El límite de 20 logins por minuto no afectó la suite.
- E2E-02 dejó una reserva activa de student1 (Rode NT-USB Microphone); se canceló como su dueño y quedaron los 8 items Available.
- **Límite de intentos en producción** (`scripts/demo-rate-limit.sh https://celd-grupo1.vercel.app 22`, usuario inexistente, 01:52 UTC, con la ventana ya limpia): intentos **1–20 → 401** e intentos **21–22 → 429** `rate-limited` con `Retry-After: 60`. Una corrida anterior, en el mismo minuto que las E2E, llegó antes al 429 porque los logins de la suite contaron en la misma ventana. Con `X-Forwarded-For` falsificado (3 IPs inventadas) la respuesta siguió siendo **429**. **Corrección del 7 dic 2026 (H7-09):** esa prueba no es concluyente, porque en ese momento cada instancia del API tenía su propio contador; se repite con el contador compartido de ADR-006.

**Release final `683e8b3` (7 dic 2026, 23:42–23:59 UTC):** `683e8b3106002103870590a1b141f3c5780408c4` = merge del PR #26 en `main`; CI de `main` en verde ([run 47948582805](https://github.com/diegoaguayooo/celd/actions/runs/47948582805): 221/221 API, 25/25 Vitest, E2E 10/10) y clon limpio en verde ([run 47948582800](https://github.com/diegoaguayooo/celd/actions/runs/47948582800)). Antes pasaron por producción `86bd138` (PR #24, CRs encendidos; DEP-01 10/10 a las 23:28) y `ce07026` (PR #25). Resultados sobre `683e8b3`:
- `/api/version` = `683e8b3…`, Healthy; login **200** con `student1`, `student2`, `staff1` y `bruckman`; el usuario técnico `sistema` → **401**.
- **CR-01:** `student2` reservó 3 items (201) y la 4.ª dio **409** "Ya tienes 3 reservas activas; el máximo es 3."
- **CR-02:** cada reserva guardó un plazo de recogida de **48.00 h**; el pickup fijó la devolución a **7.00 días**, sin "Atrasado". Se devolvió una y se cancelaron las otras dos.
- **E2E-01…06 y A11Y-01…03 contra producción: 10/10** (23:57–23:58 UTC). E2E-02 canceló su propia reserva.
- **Límite de login** (usuario inexistente): 1–20 → 401, 21 → 429 `rate-limited`, sin alternar entre instancias (antes de ADR-006 alternaba, H7-09). Con `x-vercel-forwarded-for`, `x-real-ip` o `X-Forwarded-For` falsificados siguió en 429. El log de seguridad muestra que Vercel sobrescribe esas cabeceras: la huella de la IP del cliente no cambió.
- Persistencia: 14 Returned y 53 Cancelled, 0 activas; los 8 items Available al terminar.

**Historial honesto del despliegue:** los primeros despliegues (`5937dcb`, `3e68448`, `a4b8e5d`) mostraron dos fallas que en local y CI no aparecen (una sola instancia): sesiones perdidas entre instancias (H5-09) y el session pooler de Supabase lleno (H5-10). Se corrigieron con pruebas nuevas antes de la verificación de arriba. Las reservas de prueba que deja E2E-02 se cancelaron al terminar.

### AC-15 con testigo humano (1 dic 2026)

| Campo | Valor |
|---|---|
| Destino | https://celd-grupo1.vercel.app (aprobado por el profesor: **Q-01 cerrado** el 1 dic 2026) |
| Release | `ba4e951e230b087db580ed58845d5f97452810a2` (`/api/version`) |
| Testigo | **Jeffrey** |
| Recorrido | Sign-in, Reserve → Pickup → Return, historial y SHA visible, según el checklist de `docs/operaciones.md` §4 |
| Resultado | Pass: todo funcionó como se esperaba (reportado por el equipo) |
| Repetición | **Fernando** repitió el flujo en producción por su cuenta: Pass. Esto **no** es DOC-01 (no fue un clon limpio con el README), así que AC-13 sigue parcial (actualizado 1 dic: AC-13 en Pass con DOC-01 de Fernando, ver sección DOC-01) |
| Evidencia | Sin capturas ni video de esta corrida (límite declarado). Las capturas de la verificación automatizada del mismo destino están en [`evidencia-dep01/`](evidencia-dep01/) |

## Pruebas de UI y accesibilidad automatizadas (Day 6)

Antes eran manuales y nunca se ejecutaron (MAN-UI-01, MAN-UI-02, MAN-A11Y-01). Ahora están en `e2e/tests/ui-states-a11y.spec.ts` y corren en CI en cada PR.

| Test ID | Reemplaza a | Qué verifica | Local (1 dic 2026, build con CSP) |
|---|---|---|---|
| E2E-04 | MAN-UI-01 | Catálogo con 500 → error en texto + Reintentar → carga; búsqueda sin resultados → estado vacío + Limpiar filtros; Mis reservas carga para student2 | Pass |
| E2E-05 | MAN-UI-02 | El POST de reservar llega al servidor pero **la respuesta se pierde**: la SPA no dice éxito a ciegas, consulta Mis reservas y muestra "La reserva sí quedó hecha."; el item queda Unavailable | Pass |
| A11Y-01 | MAN-A11Y-01 | Login y reserva **solo con teclado** (foco inicial, Tab, Enter); axe-core WCAG 2.1 A/AA sin violaciones *serious/critical* en login, catálogo y Mis reservas | **Falló primero** (contraste 4.13:1 en el chip activo, H6-04) → corregido → Pass |

Con las tres, la suite E2E local pasó **6 / 6** (E2E-01…05 y A11Y-01) contra API + PostgreSQL + `vite preview` con CSP.

**Límite honesto:** axe-core detecta una parte de los problemas de accesibilidad (contraste, nombres, roles), no todos; no reemplaza una prueba con lector de pantalla por una persona.

## Ensayo de respaldo y restauración (Day 6)

1 dic 2026, 01:45 UTC, PostgreSQL 16 local, commit `dfe47b0`:

| Paso | Resultado |
|---|---|
| `pg_dump --format=custom --schema=celd` de la BD local | 36 KB, < 1 s |
| `pg_restore --no-owner` en una BD **nueva** (`celd_restore`) | < 1 s |
| Conteos origen vs restaurada | Iguales: 50 items, 3 usuarios, 125 reservas, 350 eventos, 2 migraciones, 1 llave |
| API arrancado sobre la BD restaurada | Healthy; la cola de Staff devuelve las 125 reservas |
| Sesión | Una cookie emitida por el API original **sirve** en el API restaurado (la llave de Data Protection viaja en el respaldo) |

Después se borraron la BD de ensayo y el archivo. **Falta** el mismo ensayo con un respaldo de producción (Supabase): requiere la cadena de conexión, que solo tiene el equipo.

## 3. Qué falta (no se reporta como Pass)

| Qué | Por qué falta | Responsable |
|---|---|---|
| Restauración con un respaldo **de producción** | El ensayo local pasó; falta hacerlo con Supabase | Luis |
| ~~Repositorio público (H6-01)~~ | Cerrado el 1 dic 2026 | Diego |

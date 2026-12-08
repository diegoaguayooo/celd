# Requirements Traceability Matrix (RTM)

**Grupo 1** · SRS v1.1.1 · **Versión inicial: Day 1 (2 nov 2026)** · Responsable de mantenerla: **Fernando** (QA, actualiza resultados), Diego (revisa)

> Regla (NFR-TRC-001 y SRS §9.1): un requisito **no** se marca "Pass" hasta que exista una prueba ejecutada, con evidencia y SHA del commit.
>
> **Evidencia vigente: release final `683e8b3` (7 dic 2026, 23:55 UTC):** CI de `main` [run 47948582805](https://github.com/diegoaguayooo/celd/actions/runs/47948582805): **221/221** pruebas del API con PostgreSQL real (incluye IT-SEC-07c/07d/07e, IT-SEC-10, UT-ARCH-01 e IT-RES-12…16), **25/25** Vitest, **E2E 10/10**. Clon limpio en una máquina nueva: [run 47948582800](https://github.com/diegoaguayooo/celd/actions/runs/47948582800). Producción en `683e8b3`, verificada con DEP-01: E2E 10/10, 4 usuarios, CR-01 (4.ª reserva → 409) y CR-02 (plazo de 48 h, devolución a 7 días) en vivo, y el límite de login (1–20 → 401, 21 → 429; falsificar las cabeceras de IP no lo salta). SRS vigente: v1.1.1 + [v1.2 (CR-01/02)](srs/CELD-SRS-v1.2-cambios.md).
>
> **Evidencia de `7f44340` (histórica, release del Day 7 antes del feedback):** CI de `main` en `7f44340` (merge del PR #20), [run 47730334470](https://github.com/diegoaguayooo/celd/actions/runs/47730334470): **147/147** pruebas del API con PostgreSQL real (incluye IT-SEC-07, 07b, 08, 09, IT-RES-12, 12b y UT-CFG-02), **25/25** Vitest y **E2E 10/10** en Chromium (conteos confirmados en el log), imagen Docker y los 3 smoke tests de `run-local` en verde; el job `deploy` sale *skipped* (sin secretos de Vercel). **Release en producción:** `7f44340`, desplegado con la CLI y verificado con DEP-01: E2E 10/10 contra producción, 4 usuarios, persistencia (9 Returned, 37 Cancelled), cabeceras CORP/COOP y 429 `rate-limited` en vivo. Auditoría de AC-01…AC-16: [`week7/00-auditoria-final.md`](week7/00-auditoria-final.md). Las filas citan el run en el que se registró cada resultado por primera vez; todos se volvieron a confirmar en `main` en este run.
>
> **Evidencia del release `de8b944` (histórica, 3 dic 2026 UTC / 2 dic hora de PR, release `de8b944`):** CI de `main` en `de8b944` (merge del PR #18), [run 47000714319](https://github.com/diegoaguayooo/celd/actions/runs/47000714319): **140/140** pruebas del API con PostgreSQL real, **24/24** Vitest y **E2E 10/10** en Chromium (incluida E2E-06; conteos confirmados en el log), imagen Docker y los 3 smoke tests de `run-local` en verde; el job `deploy` sale *skipped* (sin secretos de Vercel). **Release en producción:** `de8b944`, desplegado con la CLI y verificado con DEP-01 (E2E 10/10 contra producción, persistencia, 4 usuarios). Trae la corrección de H6-13. Las filas citan el run en el que se registró cada resultado por primera vez; todos se volvieron a confirmar en `main`. "Pass (API)" = verificado por la API. Lo que dice "No ejecutado" no se ha corrido.
>
> **Evidencia del release `c328c9f` (histórica, 2 dic 2026):** CI de `main` en `c328c9f` (merge del PR #17), [run 46992248838](https://github.com/diegoaguayooo/celd/actions/runs/46992248838): **140/140** pruebas del API con PostgreSQL real, **24/24** Vitest y **E2E 8/8** en Chromium (conteos confirmados en el log), imagen Docker y los 3 smoke tests de `run-local` en verde; el job `deploy` sale *skipped* (sin secretos de Vercel). **Release en producción:** `c328c9f`, desplegado con la CLI y verificado con DEP-01 (E2E 8/8 contra producción, persistencia, usuario `bruckman`). Incluye el modo accesible y la paleta navy (PR #15) y el Student opcional `bruckman` (PR #17).
>
> **Evidencia de `56f56f1` (histórica, revisión final del 2 dic 2026):** CI de `main` en `56f56f1` (merge del PR #14), [run 46758590642](https://github.com/diegoaguayooo/celd/actions/runs/46758590642): **139/139** pruebas del API con PostgreSQL real, **18/18** Vitest y **E2E 6/6** en Chromium (conteos confirmados en el log del run), imagen Docker y los 3 smoke tests de `run-local` en verde; el job `deploy` sale *skipped* porque no tiene configurados los secretos de Vercel. **Release en producción:** `fbcf4cc` (merge del PR #12, [run 46693183844](https://github.com/diegoaguayooo/celd/actions/runs/46693183844), 139/139), comprobado en `/api/version` el 2 dic 2026.
>
> **Evidencia del release `ba4e951` (histórica, era la vigente el 1 dic 2026):** CI de `main` en el release `ba4e951` ([run 46558414740](https://github.com/diegoaguayooo/celd/actions/runs/46558414740)): API con PostgreSQL real, SPA, E2E en Chromium, imagen Docker y los 3 smoke tests de `run-local` en verde (el job `deploy` se omite porque no tiene configurados los secrets de Vercel; el despliegue se hizo a mano, ver DEP-01). Los conteos están en el run del PR #8 (`902ce06`): 138/138 pruebas del API y 6/6 E2E.
>
> **Evidencia del 20 nov 2026 (histórica, era la vigente hasta el Day 5):** run de GitHub Actions [44758887792](https://github.com/diegoaguayooo/celd/actions/runs/44758887792), push a `main` en el commit `db73511` (después del merge del PR #3), los 7 jobs en verde. El código es el mismo que en `b9c8c31` (run [44757739038](https://github.com/diegoaguayooo/celd/actions/runs/44757739038): 76/76 casos C# con PostgreSQL 16 en Testcontainers, 6/6 Vitest, 2/2 E2E en Chromium y 3/3 smoke tests de `run-local`). Las filas citan el run en el que se registró cada resultado por primera vez; todos se volvieron a confirmar en `main`. "Pass (API)" = verificado por la API. Lo que dice "No ejecutado" no se ha corrido.
>
> **Historial:** [42524265799](https://github.com/diegoaguayooo/celd/actions/runs/42524265799) (`42e78c6`) falló con 20 pruebas; [42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) (`a5da6fd`) primera evidencia 76/76; [42538492922](https://github.com/diegoaguayooo/celd/actions/runs/42538492922) (`42b9e65`) `main` tras PR #1; [42539109182](https://github.com/diegoaguayooo/celd/actions/runs/42539109182) (`02d1c07`) primer E2E 2/2.
>
> **Release de cierre del Day 6:** `fbcf4cc` (merge del PR #12): CI de `main` en verde ([run 46693183844](https://github.com/diegoaguayooo/celd/actions/runs/46693183844), 139/139) y DEP-01 automatizado en Pass en producción (E2E 6/6, contraseñas demo nuevas: nuevas 200 / viejas 401). El merge del PR #11 (`cefa773`) no se desplegó porque E2E-02 falló en `main` (H6-10).
>
> **Release del Day 6 (anterior):** `ba4e951` (merge del PR #8): CI de `main` en verde ([run 46558414740](https://github.com/diegoaguayooo/celd/actions/runs/46558414740)) y desplegado en https://celd-grupo1.vercel.app con DEP-01 automatizado en Pass (E2E 6/6 contra producción).
>
> **Evidencia del Day 6 (1 dic 2026):** [run 46556121751](https://github.com/diegoaguayooo/celd/actions/runs/46556121751) del PR #8, commit `902ce06`: 138 / 138 pruebas del API y **6 / 6 E2E** (E2E-01…05 y A11Y-01, que reemplazan a MAN-UI-01, MAN-UI-02 y MAN-A11Y-01), imagen y scripts en verde. **AC-14 ejecutado** en el PR #7: [run 46554342336](https://github.com/diegoaguayooo/celd/actions/runs/46554342336) rojo (`a95bd86`, defecto deliberado, 8/138 fallan) → [run 46555418421](https://github.com/diegoaguayooo/celd/actions/runs/46555418421) verde (`418f20b`, revert).
>
> **Evidencia de CI del Day 5 (1 dic 2026):** [run 46542723506](https://github.com/diegoaguayooo/celd/actions/runs/46542723506) del PR #6, commit `89f9c19` (merge de prueba `b5e526d`): **138 / 138** pruebas del API (unit + integración con PostgreSQL 16 en Testcontainers, incluidas IT-SEC-02/03/04, IT-OPS-01, IT-DATA-03/04 y PERF-01), Vitest, E2E-01/02/03 en Chromium, imagen Docker y scripts `run-local` en Linux y Windows: todo en verde. Dos corridas anteriores del mismo PR fallaron y se corrigieron: [46541918700](https://github.com/diegoaguayooo/celd/actions/runs/46541918700) (gate de migraciones sin cadena) y [46542271566](https://github.com/diegoaguayooo/celd/actions/runs/46542271566) (136/138: IT-SEC-03 e IT-DATA-03).
>
> **Day 5 (30 nov 2026), rama `week5/day5-hardening`:** evidencia **local** registrada en [`docs/week5/03-pruebas-y-evidencia.md`](week5/03-pruebas-y-evidencia.md) (PERF-01 por HTTP en `650b26b`; unit tests 105/105, SPA 16/16 y E2E 3/3 en `79f4f6e`). Las pruebas de integración del API de esta rama (incluidas las nuevas IT-OPS-01, IT-SEC-02/03, IT-DATA-03 y PERF-01 in-process) no habían corrido en CI (H5-06). **Resuelto:** corrieron en CI en el [run 46542723506](https://github.com/diegoaguayooo/celd/actions/runs/46542723506) (138/138, ver arriba) y las filas citan ese run.

**Leyenda de responsables:** L = Luis (Backend) · F = Fernando (Frontend + QA) · D = Diego
**Resultado:** No ejecutado / Pass / **Pass con limitación** (verificado, pero con un límite declarado en la fila) / Fail / Bloqueado. Feedback del Day 6: no se describe el producto como "todo verificado"; cada limitación se dice en su fila.

## 1. Requisitos funcionales (FR)

| ID | Decisión de diseño / componente | Ubicación de implementación (planeada) | Verificación / Test ID | Resp. | Resultado y evidencia | Revisión |
|---|---|---|---|---|---|---|
| FR-AUT-001 | Cookie auth + `PasswordHasher`; mensaje genérico en fallo; mismo trabajo PBKDF2 exista o no el usuario y límite de intentos (ADR-004) | `AuthController.Login`, `Auth/RateLimits.cs` | IT-AUT-01, IT-SEC-07 | L | Pass: IT-AUT-01 · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) · **Day 7:** IT-SEC-07 (429 al pasar el límite) en CI [run 47730334470](https://github.com/diegoaguayooo/celd/actions/runs/47730334470) y 429 en producción; diferencia de tiempos medida a mano (H6-14: 47.4 vs 47.6 ms) | `7f44340` |
| FR-AUT-002 | `SignOutAsync` + rotar `SecurityStamp`; `OnValidatePrincipal` lo valida en cada request | `AuthController.Logout`, `Program.cs` | IT-AUT-02, E2E-02 | L | Pass: IT-AUT-02 + E2E-02 · CI [run 42539109182](https://github.com/diegoaguayooo/celd/actions/runs/42539109182) | `02d1c07` |
| FR-AUT-003 | `GET /api/auth/me` + navegación por rol en el SPA (no es frontera de seguridad) | `AuthController.Me`, `client/src/auth/` | IT-AUT-04, E2E-01 | F | Pass: IT-AUT-04 + E2E-01 (navegación por rol) · CI [run 42539109182](https://github.com/diegoaguayooo/celd/actions/runs/42539109182) | `02d1c07` |
| FR-CAT-001 | Lista pública con disponibilidad calculada | `EquipmentController.List` | IT-CAT-01, E2E-04 | L | Pass: IT-CAT-01 (API) · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) + E2E-04 (catálogo en la UI con carga, vacío y falla; antes MAN-UI-01) · CI [run 46556121751](https://github.com/diegoaguayooo/celd/actions/runs/46556121751) | `902ce06` |
| FR-CAT-002 | `ILIKE` / `ToLower` para búsqueda + filtro de categoría; estado vacío en UI | `EquipmentController.List`, `client/src/pages/Catalog` | IT-CAT-01, E2E-04 | F/L | Pass: IT-CAT-01 (búsqueda y filtro) + E2E-04 (estado vacío en la UI) · CI [run 46556121751](https://github.com/diegoaguayooo/celd/actions/runs/46556121751) | `902ce06` |
| FR-CAT-003 | Detalle público; 404 ProblemDetails | `EquipmentController.Get` | IT-CAT-02 | L | Pass (API): IT-CAT-02 · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| FR-RES-001 | Reservar: Student desde sesión, estado `Reserved`, `CreatedAtUtc` | `ReservationsController.Create` | IT-RES-01 | L | Pass (API): IT-RES-01 · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| FR-RES-002 | "Mis reservas" filtrado por `StudentId` de la sesión | `ReservationsController.Mine` | IT-RES-01, IT-RES-04 | L | Pass (API): IT-RES-01, IT-RES-04 · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| FR-RES-003 | Cancelar vía `ReservationTransitions` | `ReservationsController.Cancel` | IT-RES-05 | L | Pass (API): IT-RES-05 · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| FR-RES-004 | Cola Staff con filtro por estado | `StaffReservationsController.List` | IT-RES-07 | L | Pass (API): IT-RES-07 · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| FR-RES-005 | Pickup `Reserved → CheckedOut` | `StaffReservationsController.Pickup` | IT-RES-07 | L | Pass (API): IT-RES-07 · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| FR-RES-006 | Return `CheckedOut → Returned` | `StaffReservationsController.Return` | IT-RES-07 | L | Pass (API): IT-RES-07 · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| FR-RES-007 | Historial cronológico (tipo, hora, actor) en detalle | `ReservationsController.Get`, `StaffReservationsController.Get` | IT-RES-10 | L | Pass (API): IT-RES-10 · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| FR-ERR-001 | ProblemDetails con `type` por categoría | Middleware de errores | IT-ERR-01 | L | Pass: IT-ERR-01 · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| FR-ERR-002 | Estados loading/empty/success/failure en el SPA | `client/src/components/AsyncState.tsx` | UT-UI-01, E2E-02, E2E-04, E2E-05 | F | Pass: E2E-04 (falla 500 → texto + Reintentar; vacío), E2E-05 (sin respuesta no se dice éxito), E2E-02, UT-UI-01 · CI [run 46556121751](https://github.com/diegoaguayooo/celd/actions/runs/46556121751) | `902ce06` |

## 2. Reglas de negocio (BR)

| ID | Decisión de diseño / componente | Ubicación de implementación (planeada) | Verificación / Test ID | Resp. | Resultado y evidencia | Revisión |
|---|---|---|---|---|---|---|
| BR-AUT-001 | Identidad y rol solo desde claims; DTOs sin campos de usuario/rol | `CurrentUser`, DTOs | IT-AUT-03 | L | Pass: IT-AUT-03 · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| BR-AUT-002 | Filtro `StudentId == CurrentUser.Id`; ajena → 404 | `ReservationsController` | IT-RES-04 | L | Pass: IT-RES-04 · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| BR-AUT-003 | `[Authorize(Roles="Staff")]` a nivel de clase | `StaffReservationsController` | IT-RES-06 | L | Pass: IT-RES-06 · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| BR-RES-001 | Chequeo de disponibilidad en el servidor | `ReservationsController.Create` | IT-RES-02 | L | Pass: IT-RES-02 · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| BR-RES-002 | Índice único parcial en BD + 409 | `CeldDbContext` (índice `ux_reservations_one_active_per_item`), `ReservationsController.Create` | IT-RES-03, IT-RES-03b | L | Pass: IT-RES-03, IT-RES-03b (PostgreSQL 16 real) · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| BR-RES-003 | Tabla estática de transiciones | `ReservationTransitions` (`TryTransition`, `Apply`; H-03) | UT-LIFE-01, UT-LIFE-02, IT-RES-08 | L | Pass: UT-LIFE-01, IT-RES-08 · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| BR-RES-004 | Estado + History Event en un solo `SaveChanges` | Acciones de los controllers; el evento lo arma `ReservationTransitions.Apply`/`CreatedEvent` y se guarda en el mismo `SaveChanges` | IT-RES-09 | L | Pass: IT-RES-09 (falla forzada en PostgreSQL) · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| BR-RES-005 | Disponibilidad calculada; reservas terminales nunca se reactivan | `EquipmentController`, `ReservationTransitions` | IT-RES-05, IT-RES-07 | L | Pass: IT-RES-05, IT-RES-07 · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| BR-RES-006 | Rechazo sin cambio ni evento; `Version` para stale | `ReservationTransitions`, concurrency token | IT-RES-08 | L | Pass: IT-RES-08, IT-RES-08b · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| BR-RES-007 | El SPA re-consulta después de cada mutación o error de red | `client/src/api/apiClient.ts` | E2E-01, E2E-05, UT-UI-01 | F | Pass: E2E-05 (respuesta perdida: la SPA consulta al servidor y dice "La reserva sí quedó hecha.") + E2E-01 + UT-UI-01 · CI [run 46556121751](https://github.com/diegoaguayooo/celd/actions/runs/46556121751) | `902ce06` |
| BR-RES-008 | No existen endpoints DELETE para reservas/historial | Contrato de API | IT-RES-11 | L | Pass: IT-RES-11 · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |

## 3. Datos (DR)

| ID | Decisión de diseño / componente | Ubicación de implementación (planeada) | Verificación / Test ID | Resp. | Resultado y evidencia | Revisión |
|---|---|---|---|---|---|---|
| DR-001 | `EquipmentItem` con `AssetCode` único | `Data/Entities.cs`, `CeldDbContext`, migración `InitialCreate` (ADR-003) | IT-DATA-01 | L | Pass: IT-DATA-01 · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| DR-002 | `User` con `PasswordHash`, `Role` | `Data/Entities`, seed | IT-DATA-01 | L | Pass: IT-DATA-01 · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| DR-003 | `Reservation` con Id, item, student, estado, `CreatedAtUtc` | `Data/Entities` | IT-RES-01 | L | Pass: IT-RES-01 · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| DR-004 | `ReservationHistoryEvent` con estado resultante, actor, UTC | `Data/Entities` | IT-RES-10 | L | Pass: IT-RES-10 · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| DR-005 | FKs + PostgreSQL persistente | `CeldDbContext` + migraciones de EF Core (ADR-003, `DatabaseInitializer.MigrateAsync`) | IT-DATA-02 (reinicio), IT-DATA-03 (BD vieja adoptada), IT-DATA-04 (arranque simultáneo) | L | Pass: IT-DATA-02, IT-DATA-03, IT-DATA-04 · CI [run 46542723506](https://github.com/diegoaguayooo/celd/actions/runs/46542723506) · persistencia tras redeploy en producción (DEP-01) | `89f9c19` |
| DR-006 | Disponibilidad calculada, sin columna denormalizada | `EquipmentController` | IT-RES-05 | L | Pass: IT-CAT-01, IT-RES-05 · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |

## 4. No funcionales (NFR)

| ID | Decisión de diseño / componente | Ubicación de implementación (planeada) | Verificación / Test ID | Resp. | Resultado y evidencia | Revisión |
|---|---|---|---|---|---|---|
| NFR-SEC-001 | Autorización en el servidor para cada acción protegida; tablas en schema `celd` (no expuestas por la API REST de Supabase) | Controllers, `[Authorize]`, `CeldDbContext` | IT-AUT-02, IT-RES-04, IT-RES-06 | L | Pass: IT-AUT-02, IT-RES-04, IT-RES-06 · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| NFR-SEC-002 | Cookie `HttpOnly`/`Secure`/`SameSite=Lax`, Antiforgery, HSTS, cabeceras de seguridad y CSP, límite de body, secretos solo en variables de entorno, dependencias sin vulnerabilidades conocidas | `Program.cs`, `client/vite.config.ts`, `server/Dockerfile`, `docs/operaciones.md` §2, gates de CI | IT-SEC-01, IT-SEC-02, IT-SEC-03, IT-SEC-04, gates de `npm audit` y `dotnet list package --vulnerable`, cookie `Secure` en producción (DEP-01) | L | Pass: IT-SEC-01/02/03/04 y gates de dependencias · CI [run 46542723506](https://github.com/diegoaguayooo/celd/actions/runs/46542723506) · cookie `secure; httponly; samesite=lax` y HSTS en producción  · **Day 7:** IT-SEC-08 (sesión de 8 h), IT-SEC-09 (CORP/COOP) y UT-CFG-02 (fail fast con contraseñas débiles) en CI [run 47730334470](https://github.com/diegoaguayooo/celd/actions/runs/47730334470); CORP/COOP en producción | `89f9c19` · `7f44340` |
| NFR-REL-001 | Índice parcial probado con PostgreSQL real (Testcontainers) | Pruebas de integración | IT-RES-03 | L | Pass: IT-RES-03, IT-RES-03b · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| NFR-REL-002 | `SaveChanges` atómico; datos persisten tras reinicio | Controllers, PostgreSQL | IT-RES-09, IT-DATA-02 | L | Pass: IT-RES-09, IT-DATA-02 · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| NFR-USAB-001 | Botones con label, estados en texto, navegación por teclado | Componentes del SPA; `e2e/tests/ui-states-a11y.spec.ts` | A11Y-01 (teclado + axe-core WCAG 2.1 A/AA) | F | Pass: login y reserva solo con teclado; axe-core sin violaciones serias en login, catálogo y Mis reservas (encontró y se corrigió un contraste de 4.13:1, H6-04) · CI [run 46556121751](https://github.com/diegoaguayooo/celd/actions/runs/46556121751) · límite: no reemplaza una prueba con lector de pantalla · **2 dic:** auditoría ampliada y modo accesible ([week6/01-accesibilidad.md](week6/01-accesibilidad.md), H6-11), con A11Y-02, A11Y-03 y UT-UI-02 nuevas; A11Y-02 y A11Y-03 Pass en CI de `main` ([run 46992248838](https://github.com/diegoaguayooo/celd/actions/runs/46992248838)) y contra producción (DEP-01 de `c328c9f`, 8/8) | `902ce06` · `c328c9f` |
| NFR-PERF-001 | 50 items / 100 reservas históricas; 3 de calentamiento + 20 medidas; límite 2 s | `tests/…/Integration/PerformanceTests.cs` (CI), `scripts/perf-check.sh` (HTTP) | PERF-01 | F | Pass: in-process en CI máx. 20.1 ms y por HTTP en CI máx. 10.9 ms ([run 46542723506](https://github.com/diegoaguayooo/celd/actions/runs/46542723506)); local máx. 7.4 ms (`650b26b`) · [tabla](week5/03-pruebas-y-evidencia.md#perf-01-local-ac-16) | `89f9c19` |
| NFR-TEST-001 | Integración con PostgreSQL real + unit de transiciones; resultados guardados por SHA | `tests/` | CI-01 | L | Pass: CI-01 (76/76 casos; resultados como artefacto por SHA) · CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| NFR-TEST-002 | Playwright Reserve → Pickup → Return + un camino negativo | `e2e/` | E2E-01, E2E-02 | F | Pass: E2E-01 y E2E-02 en Chromium (API + PostgreSQL + SPA reales) · CI [run 42539109182](https://github.com/diegoaguayooo/celd/actions/runs/42539109182) | `02d1c07` |
| NFR-TRC-001 | Este documento | `docs/rtm.md`, [`week7/00-auditoria-final.md`](week7/00-auditoria-final.md) | Revisión final del Day 7 | F | Pass: 44 de 44 requisitos y 16 de 16 AC en Pass con evidencia y SHA. La revisión final del Day 7 corrigió el ID duplicado IT-RES-11 (H7-01) y AC-02 (H7-03), y se confirmó todo en el CI de `main` del release final ([run 47730334470](https://github.com/diegoaguayooo/celd/actions/runs/47730334470)) | `7f44340` |
| NFR-DOC-001 | README (propósito, arquitectura, ciclo de vida, setup, seed, build/run/test, CI/CD, despliegue, limitaciones), contrato de API, BD, operación, ADR-001–003 | `README.md`, `docs/api.md`, `docs/base-de-datos.md`, `docs/operaciones.md`, `docs/adr/` | DOC-01 (otra persona sigue el README) | F | Pass: DOC-01 por Fernando desde un clon limpio de `ab5facb` (1 dic 2026), solo con el README; aclaró que las credenciales locales son distintas a las de producción (H6-08, corregido) · antes: ensayo de Claude (H5-07/H5-08) y clon anónimo en `79aaeff` | `ab5facb` |
| NFR-CI-001 | GitHub Actions: build + tests en PR y push; falla visible | `.github/workflows/ci.yml` | CI-01, CI-02 (falla deliberada) | L | Pass: CI-01 ([run 46556121751](https://github.com/diegoaguayooo/celd/actions/runs/46556121751)) y CI-02 / AC-14 (rojo [46554342336](https://github.com/diegoaguayooo/celd/actions/runs/46554342336) → verde [46555418421](https://github.com/diegoaguayooo/celd/actions/runs/46555418421)) | `418f20b` |
| NFR-DEP-001 | Vercel (service `frontend` estático + service `backend` en container) + Supabase PostgreSQL (ADR-002); SHA en `/api/version`; rollback documentado | `vercel.json`, `server/Dockerfile`, job `deploy` de `ci.yml`, `docs/operaciones.md` | DEP-01 | F | Pass: Q-01 aprobado por el profesor (1 dic 2026) y recorrido con testigo (Jeffrey) sobre `ba4e951` · release del Day 6 `ba4e951` (merge del PR #8) en https://celd-grupo1.vercel.app; DEP-01 automatizado Pass (E2E 6/6 contra producción, persistencia, cookie Secure, 413, 40/40 en paralelo) · re-verificado en `fbcf4cc` (6/6 E2E, contraseñas nuevas) en `c328c9f` (8/8 E2E) en `de8b944` (10/10 E2E, 3 dic 2026 UTC) en `7f44340` y en el **release final `683e8b3`** (10/10 E2E, 7 dic 2026 UTC) · [evidencia](week5/03-pruebas-y-evidencia.md#dep-01-verificación-del-despliegue-en-producción-ac-15) | `7f44340` |

## 5. Criterios de aceptación (AC)

| AC | Tests que lo cubren | Resultado | Evidencia | Revisión |
|---|---|---|---|---|
| AC-01 | IT-CAT-01, IT-CAT-02, E2E-04 | Pass | CI [run 46556121751](https://github.com/diegoaguayooo/celd/actions/runs/46556121751) | `902ce06` |
| AC-02 | IT-AUT-01, IT-AUT-02, IT-AUT-04, E2E-01, E2E-02 | Pass | API: CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) (`a5da6fd`) · navegador (Student y Staff entran; sesión cerrada no sirve): E2E-01/02 en CI [run 42539109182](https://github.com/diegoaguayooo/celd/actions/runs/42539109182) · antes decía "Pass (API)" (H7-03) | `02d1c07` |
| AC-03 | IT-RES-01, IT-RES-02 | Pass | CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| AC-04 | IT-RES-03, IT-RES-03b | Pass | CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| AC-05 | IT-RES-04 | Pass | CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| AC-06 | IT-RES-05, IT-RES-10, E2E-03 | Pass | CI [run 46542723506](https://github.com/diegoaguayooo/celd/actions/runs/46542723506) (incluye E2E-03) | `89f9c19` |
| AC-07 | IT-RES-06, IT-RES-07 | Pass | CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| AC-08 | IT-RES-07 | Pass | CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| AC-09 | UT-LIFE-01, UT-LIFE-02, IT-RES-08, IT-RES-08b | Pass | CI [run 46542723506](https://github.com/diegoaguayooo/celd/actions/runs/46542723506) | `89f9c19` |
| AC-10 | IT-RES-09, IT-RES-10 | Pass | CI [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587) | `a5da6fd` |
| AC-11 | IT-ERR-01, UT-UI-01, E2E-04, E2E-05, A11Y-01 | Pass | CI [run 46556121751](https://github.com/diegoaguayooo/celd/actions/runs/46556121751) | `902ce06` |
| AC-12 | CI-01, E2E-01, E2E-02, E2E-03 | Pass | CI [run 46542723506](https://github.com/diegoaguayooo/celd/actions/runs/46542723506) (unit, integración, E2E-01/02/03) | `89f9c19` |
| AC-13 | DOC-01 | Pass: Fernando siguió el README desde un clon limpio de `ab5facb` y todo funcionó; lo único poco claro (credenciales locales ≠ producción) se corrigió en el README (H6-08). Detalle por paso no registrado | [`docs/week5/03-pruebas-y-evidencia.md`](week5/03-pruebas-y-evidencia.md#doc-01-por-fernando-1-dic-2026-clon-limpio-de-ab5facb) | `ab5facb` |
| AC-14 | CI-02 | Pass | Rojo [46554342336](https://github.com/diegoaguayooo/celd/actions/runs/46554342336) (`a95bd86`) → verde [46555418421](https://github.com/diegoaguayooo/celd/actions/runs/46555418421) (`418f20b`), PR #7 · [detalle](week5/03-pruebas-y-evidencia.md#ac-14-demostración-de-un-check-que-falla) | `418f20b` |
| AC-15 | DEP-01 + testigo | Pass: DEP-01 automatizado en producción sobre `ba4e951` y otra vez sobre `fbcf4cc`, `c328c9f`, `de8b944` y el release final `7f44340` (E2E-01…05 y A11Y-01, persistencia, SHA visible) + recorrido con testigo (Jeffrey) y repetido por Fernando; Q-01 aprobado. Sin capturas de la corrida con testigo | [DEP-01 y testigo](week5/03-pruebas-y-evidencia.md#ac-15-con-testigo-humano-1-dic-2026) · https://celd-grupo1.vercel.app | `683e8b3` (testigo en `ba4e951`; se repite en la demo del Day 7) |
| AC-16 | PERF-01 (in-process en CI; HTTP en CI y en local) | Pass | CI [run 46542723506](https://github.com/diegoaguayooo/celd/actions/runs/46542723506) (in-process y HTTP) · local `650b26b` · [tabla y condiciones](week5/03-pruebas-y-evidencia.md#perf-01-local-ac-16) | `89f9c19` |

## 5b. Change Requests aprobados (SRS v1.2, [`srs/CELD-SRS-v1.2-cambios.md`](srs/CELD-SRS-v1.2-cambios.md))

| CR | Requisitos propuestos | Implementación | Pruebas | Resultado | Estado en producción |
|---|---|---|---|---|---|
| CR-01 | BR-RES-009, AC-17 (cupo de reservas activas por Student) | `ReservationsController.Create`, `ReservationPolicies.MaxActivePerStudent` | IT-RES-12, IT-RES-12b | Pass: CI del PR #24 ([run 47941391845](https://github.com/diegoaguayooo/celd/actions/runs/47941391845), `c8198a2`, 220/220) | Encendido (cupo 3). **Pass en producción** (`683e8b3`): la 4.ª reserva activa → 409 |
| CR-02 | BR-RES-010 (vence sin recoger), BR-RES-011 (fecha de devolución y "Atrasado"), AC-18 | `ReservationTransitions` (Expire), `ReservationPolicies`, `[ExpireOverdueReservations]`, migración `ReservationDeadlines` | IT-RES-13…16, UT-LIFE-01 | Pass: CI del PR #24 ([run 47941391845](https://github.com/diegoaguayooo/celd/actions/runs/47941391845), `c8198a2`, 220/220) | Encendido (48 h y 7 días). **Pass en producción** (`683e8b3`): plazo de 48 h al reservar y devolución a 7 días al pickup. El vencimiento en sí se prueba en CI (IT-RES-14), porque en producción habría que esperar 48 h o tocar la BD |

## 6. Catálogo de pruebas planificadas

| Test ID | Tipo | Qué verifica |
|---|---|---|
| UT-LIFE-01 | Unit | Las 3 transiciones legales se permiten y todas las demás combinaciones (estado × acción × rol) se rechazan |
| UT-LIFE-02 | Unit | `ReservationTransitions.Apply` y `CreatedEvent`: estado + evento correctos; ilegal sin efectos |
| UT-UI-01 | Unit (Vitest) | `apiClient`: CSRF en POST, body sin identidad, ProblemDetails → error, sin respuesta ≠ éxito |
| IT-AUT-01 | Integración | Login válido Student/Staff; credenciales inválidas → 401 con mensaje genérico |
| IT-AUT-02 | Integración | Después de logout, una acción protegida → 401, **incluso reusando una copia de la cookie** de antes del logout |
| IT-AUT-03 | Integración | Mandar `studentId` o `role` en el body no cambia nada |
| IT-AUT-04 | Integración | `/me` devuelve el rol correcto |
| IT-CAT-01 | Integración | Lista, búsqueda case-insensitive, filtro por categoría, combinación, resultado vacío |
| IT-CAT-02 | Integración | Item inexistente → 404 ProblemDetails |
| IT-RES-01 | Integración | Reservar item disponible → 201 `Reserved` + evento; aparece en "Mis reservas" |
| IT-RES-02 | Integración | Reservar item no disponible → 409; Staff reservando → 403 |
| IT-RES-03 | Integración (PostgreSQL real) | 10 peticiones paralelas sobre el mismo item → exactamente 1 éxito, 9 × 409 |
| IT-RES-03b | Integración (PostgreSQL real) | Insertar una 2ª fila activa saltándose el controller → el índice parcial la rechaza (23505); Cancelled/Returned no cuentan |
| IT-RES-04 | Integración | Student B no puede ver ni cancelar reserva de Student A (404) |
| IT-RES-05 | Integración | Cancelar propia `Reserved` → `Cancelled`, item Available, historial intacto |
| IT-RES-06 | Integración | Student y Visitor intentando pickup/return → 403/401 |
| IT-RES-07 | Integración | Pickup → `CheckedOut`, Return → `Returned`, el item se puede reservar de nuevo |
| IT-RES-08 | Integración | Transiciones ilegales, repetidas y stale → 409 sin evento nuevo |
| IT-RES-08b | Integración (PostgreSQL real) | Cancel del Student y pickup de Staff al mismo tiempo → exactamente uno gana (xmin) |
| IT-RES-09 | Integración (PostgreSQL real) | Falla forzada **en PostgreSQL** (`CHECK … NOT VALID` que rechaza el INSERT del evento) durante pickup y durante crear → ni estado ni evento quedan guardados. Reemplaza el plan del Day 1 (interceptor de EF Core), que fallaba antes de mandar SQL |
| IT-RES-10 | Integración | Cada creación/transición tiene su evento con actor y hora UTC, en orden |
| IT-RES-11 | Integración | `DELETE` sobre reservas → 404/405 |
| IT-ERR-01 | Integración | Forma de ProblemDetails para 400/401/403/404/409 |
| IT-SEC-01 | Integración | POST sin token CSRF → rechazado |
| IT-DATA-01 | Integración | Seed: ≥6 items, 2 Students, 1 Staff, asset codes únicos, contraseñas con hash |
| IT-DATA-02 | Integración | Los datos sobreviven un reinicio del API |
| IT-DATA-03 | Integración | Una BD creada antes de ADR-003 se adopta (baseline) sin perder datos |
| IT-OPS-01 | Integración | `/api/health` Healthy y `/api/version` |
| IT-SEC-02 | Integración | Cabeceras de seguridad y `no-store` en respuestas OK y de error |
| IT-SEC-03 | Integración | Body > 64 KB → 413 `validation` |
| IT-SEC-05 | Integración | `Seed:ResetPasswords` cambia la contraseña demo de un usuario existente y rota su `SecurityStamp` (la sesión abierta da 401); sin el flag no cambia nada (H6-09) |
| IT-SEC-06 | Integración | El Student opcional `bruckman` se crea solo si existe `Seed:BruckmanPassword`; entra con rol Student (de la sesión), recibe 403 en la cola de Staff y el seed no lo duplica ni le cambia la contraseña |
| IT-SEC-07 | Integración | Login: al pasar el límite por IP responde 429 `rate-limited` con `Retry-After`, aunque la contraseña sea correcta (ADR-004) |
| IT-SEC-07b | Integración | Crear reservas: al pasar el límite por usuario responde 429; otro Student no se ve afectado y el 429 no deja nada a medias (ADR-004) |
| IT-SEC-08 | Integración | Sesión con vida máxima absoluta: vencida → 401 aunque la cookie se renueve (ADR-004) |
| IT-SEC-09 | Integración | Cabeceras `Cross-Origin-Resource-Policy` y `Cross-Origin-Opener-Policy` en respuestas del API, también en errores |
| IT-RES-12 | Integración | CR-01: sin configurar no hay límite por Student; con límite 2 la tercera es 409 y al cancelar se libera |
| IT-RES-12b | Integración | CR-01: límite 1 y 6 reservas simultáneas del mismo Student → exactamente 1 éxito (candado de PostgreSQL) |
| IT-RES-13 | Integración | CR-02 apagado (por defecto): sin plazo, nada vence y no existe el usuario técnico (comportamiento del SRS v1.1.1) |
| IT-RES-14 | Integración | CR-02 encendido: una reserva no recogida a tiempo vence (Cancelled, evento Expired del sistema), el item se libera y Staff ya no puede entregarla |
| IT-RES-15 | Integración | CR-02 encendido: el pickup fija la devolución; pasada la fecha sale "Atrasado" (calculado) para Staff y Student; al devolver deja de estarlo |
| IT-RES-16 | Integración | CR-02 encendido: el usuario técnico `sistema` existe y no puede iniciar sesión |
| UT-CFG-02 | Unitaria | Contraseñas demo configuradas de menos de 12 caracteres se reportan (fail fast en producción, ADR-004) |
| IT-SEC-07c | Integración | El límite de login no bloquea a usuarios legítimos: 8 logins correctos seguidos con límite 3 entran; una red que falla queda frenada sin afectar a otras; la cuenta atacada entra desde otra red (ADR-006) |
| IT-SEC-07d | Integración (PostgreSQL real) | El límite de login se comparte entre dos instancias del API sobre la misma BD (ADR-006, H7-09) |
| IT-SEC-07e | Integración | La IP del cliente sale de la cabecera de la plataforma solo si está configurada: dos clientes detrás del mismo proxy tienen contadores distintos y, sin configurar, una IP inventada en la cabecera no escapa del límite (H7-10) |
| IT-SEC-10 | Integración | Matriz de propiedad: otro Student recibe 404 sin datos en detalle y cancelar, no la ve en su lista, y la reserva no cambia (ADR-005) |
| UT-ARCH-01 | Unitaria (código) | Toda consulta de `ReservationsController` a `db.Reservations` pasa por `CurrentUser.OwnedBy(User)`, salvo las excepciones marcadas (ADR-005) |
| DOC-01-REG | CI (máquina nueva) | `scripts/verificar-clon-limpio.sh` y el workflow *Clon limpio (DOC-01)*: clon anónimo, pasos del README y registro con comandos, códigos de salida, entorno y SHA |
| DEP-01-AUTO | CI (producción) | Job `deploy`: despliega el SHA de `main`, espera `/api/version`, smoke, E2E contra producción y rollback automático si falla |
| BKP-01 | Manual con script | `scripts/ensayo-respaldo-produccion.sh`: respaldo de producción, restauración en una BD nueva y comparación de conteos, huellas md5, migraciones e índice único |
| E2E-01 | Playwright | Reserve → Pickup → Return completo en el navegador |
| E2E-02 | Playwright | Camino negativo: Student intenta reservar item Unavailable / sesión cerrada |
| E2E-03 | Playwright | Reservar desde el catálogo y cancelar con confirmación; el item vuelve a Available |
| E2E-04 | Playwright | 500 del catálogo → error en texto + Reintentar; búsqueda vacía → estado vacío; Mis reservas carga |
| E2E-05 | Playwright | Respuesta perdida al reservar (el servidor sí guardó): la SPA verifica en Mis reservas antes de decir éxito |
| E2E-06 | Playwright | Búsqueda en vivo atrasada no deshace el clic al detalle (con y sin Buscar): los temporizadores de 250 ms se disparan justo después de la navegación del clic (H6-13) |
| A11Y-01 | Playwright + axe-core | Login y reserva solo con teclado; WCAG 2.1 A/AA sin violaciones serias en login, catálogo y Mis reservas |
| A11Y-02 | Playwright + axe-core | Modo accesible (botón arriba a la derecha): se opera con teclado, se guarda al recargar; con el modo activo, axe WCAG A/AA + AAA + best-practice sin violaciones en catálogo, login, detalle y Mis reservas, y sin desborde a 320 px con texto al 150 % ([auditoría](week6/01-accesibilidad.md)) |
| A11Y-03 | Playwright | Sin el modo: reflow a 320 px sin desborde en catálogo, Mis reservas y login, y la barra superior no se encima (H6-11) |
| UT-UI-02 | Vitest | `a11yPrefs`: lectura tolerante de lo guardado, valores del sistema, modo completo y atributos aplicados |
| MAN-UI-01 | Manual | Estados loading/empty/failure en catálogo, mis reservas y cola · **automatizado como E2E-04** |
| MAN-UI-02 | Manual | Respuesta perdida: el UI verifica antes de declarar éxito · **automatizado como E2E-05** |
| MAN-A11Y-01 | Manual | Acciones principales por teclado, labels visibles, estados en texto · **automatizado como A11Y-01** |
| PERF-01 | Medición | 50 items / 100 reservas: catálogo y listas < 2 s después del warm-up (`PerformanceTests` en CI; `scripts/perf-check.sh` por HTTP) |
| CI-01 | CI | GitHub Actions ejecuta build + todas las pruebas en cada PR |
| CI-02 | CI | Un test roto a propósito hace fallar el job; al arreglarlo pasa |
| DOC-01 | Manual | Alguien fuera del equipo sigue el README y corre el proyecto |
| DEP-01 | Manual (testigo) | Despliegue: SHA visible, login, reserve → pickup → return, persistencia |

# Week 2: implementación y pruebas (Profile A)

**Grupo 1** · Profile A (controller-centered / handler logic / API-integration test emphasis) · SRS v1.1.1 · ADR-001 y ADR-002 como base.

> La implementación fue generada con IA (Claude) a partir del SRS, ADR-001, ADR-002 y `docs/week1/01-arquitectura.md`. **Es una propuesta hasta que el equipo la lea, la ejecute y la pueda explicar.** Base usada como "arquitectura revisada": el material de Week 1 en este repo, porque `03-hallazgos-revision.md` todavía no tiene hallazgos del Day 2.

## 1. Qué se construyó

| Parte | Ruta | Qué contiene |
|---|---|---|
| API | `server/Celd.Api/` | ASP.NET Core 8, EF Core + Npgsql, 4 controllers, cookie auth, antiforgery, ProblemDetails |
| Pruebas API | `tests/Celd.Api.Tests/` | xUnit: 1 suite unit (UT-LIFE-01) + 23 pruebas de integración con `WebApplicationFactory` + PostgreSQL 16 en Testcontainers |
| SPA | `client/` | React 18 + TypeScript + Vite: catálogo, detalle, login, Mis reservas, cola de Staff; Vitest para `apiClient` |
| E2E | `e2e/` | Playwright: E2E-01 (Reserve → Pickup → Return) y E2E-02 (camino negativo) |
| CI | `.github/workflows/ci.yml` | Build + pruebas del API (con Docker para Testcontainers), typecheck/test/build de la SPA, E2E en Chromium (API + PostgreSQL + SPA reales) y smoke test de los scripts `run-local` |
| Imagen | `server/Dockerfile` | Para ADR-002 (Vercel Container runtime) o el plan B |

## 2. Dónde se aplica cada regla crítica (en el código)

| Regla | Archivo y lugar | Cómo |
|---|---|---|
| **BR-AUT-001** identidad desde la sesión | `Auth/CurrentUser.cs`; `Contracts/Dtos.cs` | Id y rol solo de los claims de la cookie. Ningún DTO de entrada tiene `studentId`, `userId` ni `role`. |
| **FR-AUT-002** sesión cerrada no sirve | `AuthController.Logout`; `Program.cs` → `OnValidatePrincipal` | Logout rota `User.SecurityStamp`. En cada request se compara el stamp de la cookie con la BD; si no coincide → 401. |
| **BR-AUT-002** solo mis reservas | `ReservationsController` (`Get`, `Mine`, `Cancel`) | Toda consulta: `r.StudentId == CurrentUser.Id(User)`. Reserva ajena → 404 (Q-06). |
| **BR-AUT-003** solo Staff hace pickup/return | `StaffReservationsController` | `[Authorize(Roles = "Staff")]` a nivel de clase. Students → 403, anónimos → 401. |
| **Q-15** Staff no reserva | `ReservationsController` | `[Authorize(Roles = "Student")]` a nivel de clase. |
| **BR-RES-002** una reserva activa por item | `Data/CeldDbContext.cs` (índice `ux_reservations_one_active_per_item`); `ReservationsController.Create` | **Garantía:** índice único parcial `WHERE "Status" IN ('Reserved','CheckedOut')`. El chequeo previo del controller solo da un mensaje claro; la violación del índice (`23505` con ese nombre) → 409. |
| **BR-RES-003** transiciones legales | `Domain/ReservationTransitions.cs`; usado por `ReservationsController.Cancel` y `StaffReservationsController.Transition` | Tabla `(estado, acción) → (destino, rol, tipo de evento)`. Cualquier otra combinación → 409. |
| **BR-RES-006** sin doble éxito, carreras | `Reservation.Version` mapeado a `xmin` (`IsRowVersion`) | Si dos peticiones leen la misma reserva y ambas intentan cambiarla, el segundo `UPDATE` no encuentra el `xmin` → `DbUpdateConcurrencyException` → 409, sin evento. |
| **BR-RES-004** estado + evento atómicos | Cada acción que cambia estado (`Create`, `Cancel`, `Transition`) | El cambio y su `ReservationHistoryEvent` se agregan al mismo `DbContext` y se guardan con **un solo** `SaveChangesAsync()` (EF Core usa una transacción). |
| **BR-RES-005/DR-006** disponibilidad | `EquipmentController` | Se calcula con una subconsulta de reservas activas; no hay columna `IsAvailable`. |
| **BR-RES-008** no borrar | Todos los controllers | No existe ninguna acción `DELETE`. |
| **FR-ERR-001** errores consistentes | `Errors/Problems.cs`; `Program.cs` | ProblemDetails con `type` = `validation`, `unauthenticated`, `forbidden`, `not-found`, `conflict`, `server-error`. Excepciones → 500 sin detalles internos. |
| **NFR-SEC-002** CSRF y cookies | `Auth/RequireAntiforgeryFilter.cs`; `Program.cs` | Todo POST exige `X-CSRF-TOKEN` (→ 403 si falta). Cookie `HttpOnly`, `SameSite=Lax`, `Secure` en producción. |
| **BR-RES-007** estado autoritativo (cliente) | `client/src/api/apiClient.ts`, `ItemDetailPage`, `ReservationPanel` | Después de cada acción (éxito, error o sin respuesta) la SPA vuelve a pedir el estado. Sin respuesta → `UnknownOutcomeError` y re-consulta antes de decir éxito o falla. |

### Corrección a lo que dijimos en el Day 2 (slide 9)

En la presentación dijimos que la columna `Version` detecta "pantallas viejas" (Staff con versión 3, Student cancela → versión 4). En la implementación, **el cliente no manda la versión**: el servidor siempre recarga la reserva. Por eso:

- **Pantalla vieja** (la acción llega después del cambio): la detecta `ReservationTransitions`, porque el estado actual ya no permite la acción → 409. Prueba: IT-RES-08.
- **Carrera real** (las dos acciones llegan casi al mismo tiempo y las dos leen `Reserved`): la detecta `xmin` → 409. Prueba: IT-RES-08b.

El resultado para el usuario es el mismo (409, sin evento), pero el mecanismo es distinto. Hay que explicarlo así en la defensa.

## 3. Pruebas

### 3.1 Inventario

| Test ID | Archivo | Qué verifica | AC |
|---|---|---|---|
| UT-LIFE-01 | `Unit/ReservationTransitionsTests.cs` | Matriz completa estado × acción × rol: exactamente 3 legales | AC-09 |
| IT-AUT-01 | `Integration/AuthTests.cs` | Login válido; usuario o contraseña mal → mismo 401 genérico | AC-02 |
| IT-AUT-02 | `Integration/AuthTests.cs` | Después del logout, la sesión **y una copia de la cookie** → 401 | AC-02 |
| IT-AUT-03 | `Integration/AuthTests.cs` | `studentId`/`role` en el body se ignoran | AC-05 |
| IT-AUT-04 | `Integration/AuthTests.cs` | `/me` da el rol; anónimo → 401 | AC-02 |
| IT-SEC-01 | `Integration/AuthTests.cs` | POST sin CSRF → 403, sin cambios | AC-02 |
| IT-CAT-01 | `Integration/CatalogTests.cs` | Lista pública, búsqueda sin mayúsculas, categoría, combinación, vacío, `%` literal | AC-01 |
| IT-CAT-02 | `Integration/CatalogTests.cs` | Detalle; item inexistente → 404 | AC-01 |
| IT-RES-01 | `Integration/ReservationFlowTests.cs` | Reservar → 201 `Reserved` + evento; en Mis reservas; item Unavailable | AC-03 |
| IT-RES-02 | `Integration/ReservationFlowTests.cs` | 409 ocupado, 403 Staff, 401 anónimo, 404 item, 400 body | AC-03 |
| **IT-RES-03** | `Integration/ConcurrencyAndAtomicityTests.cs` | **10 reservas en paralelo → 1 × 201, 9 × 409, 1 fila activa, 1 evento** | **AC-04** |
| **IT-RES-03b** | `Integration/ConcurrencyAndAtomicityTests.cs` | **El índice rechaza una 2ª fila activa aunque se salte el controller; Cancelled/Returned no cuentan** | **AC-04** |
| IT-RES-04 | `Integration/ReservationFlowTests.cs` | Student B no ve ni cancela la reserva de A (404) | AC-05 |
| IT-RES-05 | `Integration/ReservationFlowTests.cs` | Cancelar propia → Cancelled, item Available, historial | AC-06 |
| IT-RES-06 | `Integration/ReservationFlowTests.cs` | Student/anónimo → 403/401 en pickup, return y cola | AC-07 |
| IT-RES-07 | `Integration/ReservationFlowTests.cs` | Cola con filtro; pickup; return; otro Student reserva de nuevo | AC-07, AC-08 |
| IT-RES-08 | `Integration/ReservationFlowTests.cs` | Ilegales, repetidas y obsoletas → 409 sin evento nuevo | AC-09 |
| IT-RES-08b | `Integration/ReservationFlowTests.cs` | Cancel y pickup a la vez → exactamente uno gana (`xmin`) | AC-09 |
| **IT-RES-09** | `Integration/ConcurrencyAndAtomicityTests.cs` | **Falla forzada en la BD durante pickup y durante crear → ni estado ni evento** | **AC-10** |
| **IT-RES-10** | `Integration/ConcurrencyAndAtomicityTests.cs` | **Cada operación aceptada = 1 evento con actor y hora UTC, en orden** | **AC-10** |
| IT-RES-11 | `Integration/ReservationFlowTests.cs` | `DELETE` → 405/404, nada se borra | — |
| IT-ERR-01 | `Integration/ErrorsAndDataTests.cs` | 400/401/403/404/409 con la misma forma y sin detalles internos | AC-11 |
| IT-DATA-01 | `Integration/ErrorsAndDataTests.cs` | Seed: ≥6 items, 2 Students, 1 Staff, contraseñas con hash | AC-13 |
| IT-DATA-02 | `Integration/ErrorsAndDataTests.cs` | Los datos sobreviven un reinicio; el seed no se duplica | AC-15 (parcial) |
| UT-UI-01 | `client/src/api/apiClient.test.ts` | CSRF en POST, body sin identidad, ProblemDetails → error, sin respuesta ≠ éxito | AC-11 |
| E2E-01 | `e2e/tests/lending-flow.spec.ts` | Reserve → Pickup → Return en el navegador | AC-12 |
| E2E-02 | `e2e/tests/lending-flow.spec.ts` | Item ocupado no se reserva; sesión cerrada no sirve | AC-12 |

Respecto al plan de Week 1 (21 de integración) hay **2 adicionales**: IT-RES-03b e IT-RES-08b.

### 3.2 Cómo se garantiza que AC-04 y AC-10 son "provider-faithful"

- Corren contra **PostgreSQL 16 real** en Docker (Testcontainers), con el schema creado desde el mismo modelo de EF Core que usa el API. **No se usa el proveedor InMemory en ninguna prueba.**
- **AC-04:** IT-RES-03 usa peticiones HTTP reales en paralelo. Como el chequeo previo del controller puede ganar la carrera por timing, **IT-RES-03b** prueba el índice directamente: inserta una 2ª fila activa saltándose el controller y exige el error `23505` con el nombre del índice. Así la garantía de la BD queda probada aunque el timing no cruce las peticiones.
- **AC-10:** IT-RES-09 no simula la falla en C#. Agrega un `CHECK ... NOT VALID` en la tabla de historial para que **PostgreSQL** rechace el INSERT del evento dentro de la misma transacción en la que el UPDATE del estado sí se ejecuta. Si la reserva quedara en `CheckedOut`, la atomicidad estaría rota.

### 3.3 Pasos para ejecutar

**Requisitos:** .NET SDK 8, Docker en marcha (para Testcontainers), Node.js 20.

```bash
# 1) API: unit + integración (levanta PostgreSQL en Docker automáticamente)
dotnet test Celd.sln --logger "trx;LogFileName=server-tests.trx" --results-directory TestResults

# Solo AC-04 y AC-10
dotnet test Celd.sln --filter "FullyQualifiedName~ConcurrencyAndAtomicityTests"

# 2) SPA
cd client && npm ci && npm run typecheck && npm test && npm run build

# 3) E2E (necesita la app corriendo con una BD recién sembrada, ver README)
cd e2e && npm ci && npx playwright install chromium
CELD_STUDENT1_PASSWORD=... CELD_STUDENT2_PASSWORD=... CELD_STAFF_PASSWORD=... npx playwright test
```

Guardar la evidencia: el `.trx` de `TestResults/`, el log de Vitest y el reporte de Playwright, cada uno con el SHA (`git rev-parse HEAD`).

### 3.4 Qué se ejecutó y qué no

**Ejecutado** (evidencia real, no escrita a mano):

| Qué | Dónde se ejecutó | Commit | Resultado |
|---|---|---|---|
| UT-LIFE-01 + las 23 pruebas de integración (76 casos en total, contando cada caso de la matriz de UT-LIFE-01) | GitHub Actions, [run 42524505587](https://github.com/diegoaguayooo/celd/actions/runs/42524505587), job "API (.NET 8)", PostgreSQL 16 en Testcontainers | `a5da6fd` | **76 / 76 pasaron**. Artefacto `.trx`: `server-test-results-fbafd74…` (SHA del merge de prueba del PR) |
| UT-UI-01 (Vitest, 6 pruebas) + typecheck + build de la SPA | Mismo run, job "SPA"; también en el entorno de Claude | `a5da6fd` | Pasó |
| Typecheck de los specs de Playwright | Mismo run, job "Specs de Playwright compilan" | `a5da6fd` | Pasó (en ese run solo compilaron; se ejecutan desde el PR #2, ver abajo) |
| Primer run, antes de un arreglo | GitHub Actions, [run 42524265799](https://github.com/diegoaguayooo/celd/actions/runs/42524265799) | `42e78c6` | **20 pruebas fallaron** (500 por atributos de validación en las propiedades de un `record`). Se arregló en `a5da6fd`. Muestra que las pruebas sí detectan fallas reales. |
| E2E-01 y E2E-02 (Playwright, Chromium) | GitHub Actions, [run 42539109182](https://github.com/diegoaguayooo/celd/actions/runs/42539109182), job "E2E en Chromium": API + PostgreSQL 16 + SPA reales, BD recién sembrada | `02d1c07` | **2 / 2 pasaron**. Reporte HTML, capturas por paso, video y trace en el artefacto `e2e-report-…` |

**No ejecutado** (no hay resultado; no se debe reportar como Pass):

- MAN-UI-01, MAN-UI-02, MAN-A11Y-01 (manuales).
- PERF-01 (no existe el script).
- CI-02 (falla deliberada), DOC-01, DEP-01.
- Ninguna prueba se ha corrido contra Supabase; tampoco hace falta para la evidencia (ADR-002, regla 3).

Limitaciones de la evidencia: son pocos runs. Las pruebas de concurrencia (IT-RES-03, IT-RES-08b) dependen del timing: que pasen no garantiza que las peticiones se cruzaron de verdad. Por eso IT-RES-03b prueba el índice de forma determinista. Conviene correr la suite varias veces (por ejemplo 10) antes de la defensa para descartar pruebas inestables.

## 4. Smells y trade-offs (para la revisión del Day 3)

| # | Smell / trade-off | Dónde | Impacto | Propuesta |
|---|---|---|---|---|
| S-01 | **Lógica de transición + creación del History Event repetida en dos controllers** (`ReservationsController.Cancel` y `StaffReservationsController.Transition`): cargar, validar con la tabla, cambiar estado, crear evento, guardar, traducir `DbUpdateConcurrencyException`. | Controllers | Si alguien cambia una copia y no la otra, las reglas divergen. **Es exactamente el criterio que ADR-001 fijó para cambiar a la alternativa (domain methods).** | Decisión del equipo en el Day 3: agregar fila al historial de ADR-001 y mover a `Reservation.Cancel/RecordPickup/RecordReturn`, o justificar por qué se mantiene. **No se cambió aquí** para no tomar esa decisión por el equipo. |
| S-02 | Controllers largos (Create ≈ 60 líneas) con acceso directo a `DbContext`. | `ReservationsController` | Más difícil de leer y de probar sin HTTP. | Aceptado por Profile A; lo cubren las pruebas de integración. |
| S-03 | **No hay migraciones de EF Core.** El schema se crea al arrancar desde `GenerateCreateScript()` si `celd."Reservations"` no existe. | `Data/DatabaseInitializer.cs` | Cualquier cambio de modelo después del primer despliegue no se aplica. | Antes de Week 4: `dotnet ef migrations add InitialCreate` y reemplazar el inicializador por `Database.MigrateAsync()`. |
| S-04 | `OnValidatePrincipal` hace una consulta a la BD en **cada** request autenticado. | `Program.cs` | Costo extra (1 consulta por request); sin efecto visible a 50 items/100 reservas, pero hay que medirlo en PERF-01. | Aceptado: es lo que cumple FR-AUT-002 con cookie copiada. |
| S-05 | El chequeo previo de disponibilidad duplica lo que hace el índice. | `ReservationsController.Create` | Dos lugares; si alguien quita el índice, el chequeo da una falsa sensación de seguridad. | Mantener: da el mensaje claro; IT-RES-03b falla si alguien quita el índice. |
| S-06 | Login también exige CSRF (la SPA pide `/api/auth/csrf` antes). | `RequireAntiforgeryFilter` | Un paso extra para clientes. | Aceptado: evita *login CSRF*. |
| S-07 | `ReservationMapping` (proyección a DTOs) es compartida por dos controllers. | `Contracts/ReservationMapping.cs` | Es una pieza compartida que no está en la lista de ADR-001 (solo `CurrentUser` y `ReservationTransitions`). | Solo da forma a las respuestas, no tiene reglas. El equipo debe aprobarla o pedir que se duplique. |
| S-08 | E2E depende de una BD recién sembrada (los items de prueba deben estar Available). | `e2e/` | Correr E2E dos veces seguidas sin reiniciar la BD falla. | **Resuelto en CI** (PR #2: el job E2E usa una BD efímera recién sembrada). En local: `run-local --reset`. |
| S-09 | PERF-01 (50 items / 100 reservas) no tiene script todavía. | — | NFR-PERF-001 sin verificar. | Agregar un seed de rendimiento en Week 2/3. |
| S-10 | Accesibilidad solo revisada en el código (labels, `role="status"/"alert"`, foco visible), no con una persona usando teclado. | `client/` | NFR-USAB-001 sin evidencia. | MAN-A11Y-01 manual. |

## 5. Preguntas abiertas que afectan el código

- **Q-01** (Vercel + Supabase) sigue sin aprobar: el `Dockerfile` sirve igual para el plan B.
- **Q-02** (environment sheet): se usó .NET 8, Node 20 y PostgreSQL 16 en pruebas. Si el profesor fija otras versiones, cambiar `global.json`, `ci.yml` y la imagen de Testcontainers.
- **Q-06** (404 vs 403): se implementó **404**, confirmado por el equipo.
- **Q-16** (reenviar Reservar): se implementó **409**; la SPA re-consulta Mis reservas para decir si la reserva sí quedó hecha.

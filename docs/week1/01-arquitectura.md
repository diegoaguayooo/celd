# CELD: Arquitectura propuesta (Week 1)

**Grupo:** 1 · **Profile:** A (controller-centered / handler logic / API-integration test emphasis) · **SRS:** v1.1.1 (propuesta) · **Estado:** Propuesta original, Day 1 (2 nov 2026)

> Esto es una **propuesta**, no evidencia. Ningún requisito se marca como cumplido hasta que exista una prueba ejecutada contra un commit identificado (SRS §9.1).

## 1. Diagrama de componentes

![Arquitectura](../diagrams/arquitectura.png)

Fuente editable: `docs/diagrams/arquitectura.mmd`.

## 2. Qué significa Profile A en este diseño

- La lógica de cada caso de uso vive **dentro de la acción del controller** (no hay capa de servicios ni repositorios genéricos).
- Los controllers usan `CeldDbContext` directamente.
- Solo hay dos piezas compartidas, para no duplicar reglas críticas:
  - `CurrentUser`: obtiene `UserId` y `Role` del `ClaimsPrincipal` de la sesión validada (BR-AUT-001).
  - `ReservationTransitions`: tabla estática con las 3 transiciones legales y el rol requerido (BR-RES-003).
- Las pruebas principales son **pruebas de integración contra la API real** (`WebApplicationFactory` + PostgreSQL real vía Testcontainers).

## 3. Responsabilidades

| Componente | Responsabilidad | Requisitos principales |
|---|---|---|
| React SPA | Mostrar catálogo, reservas y cola Staff. Estados loading/empty/success/failure. Después de cada mutación **re-consulta al servidor**; nunca confía en su propio estado. | FR-CAT-*, FR-ERR-002, BR-RES-007, NFR-USAB-001 |
| `apiClient` (cliente) | `fetch` con `credentials: 'include'`, envía header `X-CSRF-TOKEN`, traduce ProblemDetails a mensajes. Si no llega respuesta, muestra "verificando estado" y re-consulta. | FR-ERR-002, UC-002 E7.1, NFR-SEC-002 |
| Middleware | Cookie authentication con validación de sesión en el servidor (`OnValidatePrincipal` compara el `SecurityStamp` de la cookie con la BD), Antiforgery, manejo global de errores → ProblemDetails. API responde 401/403, nunca redirect a login. | BR-AUT-001, FR-AUT-002, NFR-SEC-002, FR-ERR-001 |
| `AuthController` | Login (mensaje genérico si falla), logout (borra la cookie **y** rota el `SecurityStamp`, así una cookie copiada deja de servir), `me` (rol y nombre), token CSRF. | FR-AUT-001–003 |
| `EquipmentController` | Lista con búsqueda case-insensitive y filtro por categoría; detalle; 404 controlado. Público. | FR-CAT-001–003 |
| `ReservationsController` | Solo `Student`. Reservar, listar las mías, ver detalle + historial, cancelar. Toda consulta filtra por `StudentId == CurrentUser.Id`. | FR-RES-001–003, 007, BR-AUT-002 |
| `StaffReservationsController` | Solo `Staff`. Cola con filtro por estado, detalle + historial, pickup, return. | FR-RES-004–007, BR-AUT-003 |
| `ReservationTransitions` | Fuente única de transiciones legales. | BR-RES-003, BR-RES-006 |
| `CeldDbContext` | Modelo EF Core, índice único parcial, concurrency token, seed. | DR-001–006 |
| PostgreSQL (Supabase) | Garantía final de "una sola reserva activa por item". | BR-RES-002, NFR-REL-001 |

## 4. Contrato de API (borrador)

| Método | Ruta | Rol | Éxito | Fallos controlados |
|---|---|---|---|---|
| POST | `/api/auth/login` | Público | 200 + cookie | 401 genérico |
| POST | `/api/auth/logout` | Autenticado | 204 | 401 |
| GET | `/api/auth/me` | Autenticado | 200 `{id, displayName, role}` | 401 |
| GET | `/api/auth/csrf` | Público | 200 token | |
| GET | `/api/equipment?search=&category=` | Público | 200 lista con `available` | 400 |
| GET | `/api/equipment/{id}` | Público | 200 | 404 |
| POST | `/api/reservations` body `{equipmentItemId}` | Student | 201 `Reserved` | 401, 403, 404, 409 |
| GET | `/api/reservations/mine` | Student | 200 | 401, 403 |
| GET | `/api/reservations/{id}` | Student (dueño) | 200 + historial | 404 si no es suyo |
| POST | `/api/reservations/{id}/cancel` | Student (dueño) | 200 `Cancelled` | 404, 409 |
| GET | `/api/staff/reservations?status=` | Staff | 200 | 401, 403 |
| GET | `/api/staff/reservations/{id}` | Staff | 200 + historial | 404 |
| POST | `/api/staff/reservations/{id}/pickup` | Staff | 200 `CheckedOut` | 403, 404, 409 |
| POST | `/api/staff/reservations/{id}/return` | Staff | 200 `Returned` | 403, 404, 409 |

El body de reservar **solo** lleva `equipmentItemId`. El servidor ignora cualquier `studentId` o `role` que mande el cliente (BR-AUT-001).

## 5. Modelo de datos

| Tabla | Campos | Restricciones |
|---|---|---|
| `EquipmentItems` | Id, AssetCode, Name, Category, Description | AssetCode único |
| `Users` | Id, UserName, DisplayName, PasswordHash, Role, SecurityStamp | UserName único; hash con `PasswordHasher<T>`; `SecurityStamp` cambia en cada logout |
| `Reservations` | Id, EquipmentItemId, StudentId, Status, CreatedAtUtc, Version | **Índice único parcial** en `EquipmentItemId` donde `Status IN ('Reserved','CheckedOut')`; `Version` = concurrency token |
| `ReservationHistoryEvents` | Id, ReservationId, EventType, ResultingStatus, ActorUserId, OccurredAtUtc | FK a Reservation y User |

**Disponibilidad:** se **calcula** (no hay columna `IsAvailable`): un item está Available si no existe una Reservation activa. Así no hay dato duplicado que se desincronice (DR-006).

**Borrado:** no existe endpoint de DELETE para Reservations ni History (BR-RES-008).

## 6. Dónde se aplica cada regla crítica

| Regla | Dónde se aplica | Cómo | Qué pasa si falla |
|---|---|---|---|
| **BR-AUT-001** identidad del servidor | Middleware de cookie auth + `CurrentUser` | Id y rol salen de los claims de la cookie validada. Los DTOs no tienen campos de usuario/rol. | 401 |
| **FR-AUT-002** sesión cerrada no sirve | `AuthController.Logout` + `OnValidatePrincipal` | Logout rota el `SecurityStamp`; en cada request el servidor compara el stamp de la cookie con la BD. Una cookie copiada antes del logout queda inválida. | 401 |
| **BR-AUT-002** solo mis reservas | `ReservationsController` | Toda consulta es `Where(r => r.Id == id && r.StudentId == CurrentUser.Id)`. | **404** (no revela que existe) |
| **BR-AUT-003** solo Staff hace pickup/return | `[Authorize(Roles="Staff")]` en `StaffReservationsController` | Atributo a nivel de clase; el UI no es la frontera. | 401 / 403 |
| **BR-RES-002** una sola reserva activa | **Base de datos** (índice único parcial) + chequeo previo en el controller | El chequeo previo da un mensaje rápido; el índice es la garantía real bajo concurrencia. `DbUpdateException` por violación única → 409. | 409 Conflict, sin reserva creada |
| **BR-RES-003** transiciones legales | `ReservationTransitions` consultado por cancel, pickup y return | Valida `(estadoActual, acción, rol)`. Cualquier otra combinación se rechaza. | 409 |
| **BR-RES-003/006** acciones obsoletas (stale) | `Version` como concurrency token | Si dos personas actúan sobre la misma reserva, el segundo `SaveChanges` lanza `DbUpdateConcurrencyException`. | 409, sin History Event |
| **BR-RES-004** estado + historial atómico | Cada acción del controller | Cambio de estado **y** History Event se agregan al mismo `DbContext` y se guardan en **un solo `SaveChanges`** (EF lo envuelve en una transacción). | Rollback completo, 500 controlado |
| **BR-RES-007** estado autoritativo | Cliente | Después de toda mutación (o error de red) el cliente vuelve a pedir el estado. | |
| **NFR-SEC-002** CSRF y cookies | Middleware | Antiforgery en todo POST; cookie `HttpOnly`, `Secure`, `SameSite=Lax`. | 400/403 |

## 7. Flujos (pregunta 1 del Day 2)

| Caso de uso | Flujo en el servidor |
|---|---|
| Reservar (UC-002) | Auth Student → existe item → chequeo previo de reserva activa → crear `Reserved` + evento `Created` → `SaveChanges` → si choca el índice único: 409. |
| Cancelar (UC-003) | Auth Student → buscar reserva **suya** → `ReservationTransitions.Allows(Reserved→Cancelled, Student)` → cambiar estado + evento → `SaveChanges` (Version) → item queda Available automáticamente. |
| Pickup (UC-004) | Auth Staff → buscar reserva → `Reserved→CheckedOut` permitido → estado + evento → `SaveChanges`. |
| Return (UC-005) | Auth Staff → buscar reserva → `CheckedOut→Returned` permitido → estado + evento → `SaveChanges` → item Available. Un segundo return → 409, sin evento nuevo. |

![Ciclo de vida](../diagrams/ciclo-de-vida.png)

## 8. Errores (FR-ERR-001)

Todas las fallas usan **ProblemDetails** (RFC 7807) con un campo `type` estable:

| Categoría | HTTP | `type` |
|---|---|---|
| Validación | 400 | `validation` |
| Sin autenticación | 401 | `unauthenticated` |
| Sin permiso | 403 | `forbidden` |
| No encontrado | 404 | `not-found` |
| Conflicto de estado | 409 | `conflict` |
| Error interno | 500 | `server-error` (sin detalles internos) |

## 9. Topología de despliegue (decisión del equipo, **pendiente de aprobación del profesor**; ver ADR-002)

| Pieza | Dónde | Detalle |
|---|---|---|
| React SPA | **Vercel**, service `frontend` | Build estático de Vite. |
| ASP.NET Core API | **Vercel**, service `backend` (Container runtime) | Vercel no tiene runtime nativo de .NET; corre como imagen desde un `Dockerfile`. El Container runtime está en **Beta**. |
| Ruteo | `vercel.json` con `rewrites`: `/api/*` → backend, lo demás → frontend | Un solo dominio: la cookie es first-party y `SameSite=Lax` funciona sin configuración extra. |
| PostgreSQL | **Supabase**, conectado por el **session pooler** | PostgreSQL real; EF Core con Npgsql. |
| Integración con Claude | Conectores oficiales de Supabase y Vercel (MCP) | Solo contra un proyecto/branch de **dev**, nunca la BD del despliegue final. |

**Reglas para que Supabase no rompa el SRS:**
1. Supabase se usa **solo como PostgreSQL**. Nada de Supabase Auth: el SRS exige cookie auth de ASP.NET Core y deja fuera los identity providers externos.
2. Las tablas viven en el schema **`celd`** (`HasDefaultSchema("celd")`), no en `public`, porque Supabase expone `public` por su API REST automática.
3. Las pruebas de integración siguen usando PostgreSQL en **Testcontainers**. Lo que Claude ejecute por MCP no es evidencia para el RTM.
4. La cadena de conexión vive en las variables de entorno de Vercel, nunca en el repo.

**Plan B:** el mismo `Dockerfile` corre en Render o Azure App Service sin cambiar código.

El SRS §2.2 exige Azure o un equivalente **aprobado por el profesor** (Q-01). No podemos reclamar despliegue en Azure si no se hace (SRS §7).

## 10. Riesgos de esta propuesta

| Riesgo | Impacto | Mitigación |
|---|---|---|
| Controllers gordos con lógica repetida (cancel/pickup/return se parecen mucho) | Mantenibilidad | Tabla `ReservationTransitions` compartida; revisar en Day 3 si conviene moverlo a métodos de la entidad (ver ADR-001, alternativa). |
| Lógica en controllers es difícil de probar con unit tests | Cobertura | Profile A pone el énfasis en pruebas de integración contra la API con PostgreSQL real. |
| Concurrencia probada con un proveedor falso (InMemory/SQLite) daría falsa confianza | NFR-REL-001 | Testcontainers con PostgreSQL en local y en GitHub Actions. |
| Despliegue Vercel + Supabase no aprobado | NFR-DEP-001 | Pregunta abierta Q-01; plan B Render/Azure con el mismo `Dockerfile`. |
| Container runtime de Vercel en Beta | NFR-DEP-001 | Plan B listo; documentar en el README. |
| Cold start (Vercel apaga el container tras 5 min sin tráfico) | Demo | Warm-up antes de la demo; PERF-01 se mide en local. |
| Tablas expuestas por la API REST de Supabase | NFR-SEC-001 | Schema `celd`, no `public`. |
| Logout que no invalida una cookie copiada | FR-AUT-002 | `SecurityStamp` rotado en logout + validación en cada request (IT-AUT-02). Hallazgo de revisión interna del equipo. |
| Forzar una falla de persistencia para AC-10 | Evidencia | Interceptor de EF Core en el host de pruebas que lanza excepción en `SaveChanges`. |

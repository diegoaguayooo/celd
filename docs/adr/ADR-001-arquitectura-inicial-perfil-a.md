# ADR-001: Arquitectura inicial controller-centered (Profile A)

| Campo | Valor |
|---|---|
| Estado | **Propuesto** (Day 1, 2 nov 2026) |
| Grupo | 1 |
| Decisores | Diego Aguayo, Fernando Colombo, Luis Cátala |
| Requisitos afectados | BR-AUT-001–003, BR-RES-001–008, FR-RES-001–007, DR-003–006, NFR-REL-001–002, NFR-TEST-001 |

> Regla del curso: la decisión original de este ADR **no se borra**. Las revisiones del Day 3 se agregan en la sección "Historial de revisiones".

## Contexto

CELD es un producto pequeño pero con reglas estrictas: una sola reserva activa por item aun con peticiones concurrentes, solo 3 transiciones legales, historial atómico y autorización hecha por el servidor. El stack está fijado por el SRS (React + TS, ASP.NET Core Web API, EF Core, base de datos relacional, cookie auth). Al Grupo 1 se le asignó **Profile A** como hipótesis inicial: lógica en los controllers y énfasis en pruebas de integración de API.

## Decisión

1. **Controllers como manejadores de casos de uso.** Cuatro controllers (`Auth`, `Equipment`, `Reservations` para Student, `StaffReservations` para Staff). Cada acción contiene su lógica y usa `CeldDbContext` directamente. Sin capa de servicios ni repositorios genéricos.
2. **Dos helpers compartidos y nada más:** `CurrentUser` (identidad desde la sesión) y `ReservationTransitions` (tabla estática de transiciones legales). Existen porque duplicar estas reglas en varios controllers es el riesgo más grande del Profile A.
3. **La base de datos garantiza la invariante de concurrencia:** índice único parcial sobre `Reservations(EquipmentItemId)` filtrado por `Status IN ('Reserved','CheckedOut')`. El controller hace un chequeo previo solo para dar un mensaje rápido; la violación del índice se traduce a 409.
4. **Concurrencia en transiciones:** columna `Version` como concurrency token optimista. Una acción basada en una pantalla vieja falla con 409.
5. **Atomicidad:** el cambio de estado y su History Event se guardan en **un solo `SaveChanges`**, que EF Core ejecuta dentro de una transacción.
6. **Disponibilidad calculada**, no almacenada (evita inconsistencias, DR-006).
7. **Autorización por atributos** (`[Authorize(Roles=...)]`) a nivel de controller + filtro de propiedad en cada consulta de Student. Un Student que pide una reserva ajena recibe 404.
8. **Errores** como ProblemDetails con `type` estable por categoría.
9. **Pruebas:** principalmente de integración contra la API (`WebApplicationFactory` + PostgreSQL vía Testcontainers), más unit tests de la tabla de transiciones y E2E con Playwright.

## Alternativa considerada: lógica del ciclo de vida en la entidad (domain methods)

`Reservation` tendría métodos `Cancel(actor)`, `RecordPickup(actor)`, `RecordReturn(actor)` que validan la transición y **crean ellos mismos** el History Event. Los controllers solo cargarían la entidad, llamarían el método y guardarían.

| Criterio | Profile A (decisión) | Domain methods (alternativa) |
|---|---|---|
| Lugares donde vive la regla de transición | Tabla compartida + 3 acciones que deben acordarse de usarla | 1 (la entidad) |
| Riesgo de olvidar el History Event | Medio (cada acción lo crea) | Bajo (lo crea el método) |
| Unit testing sin HTTP | Difícil | Fácil |
| Simplicidad para un equipo de 3 | Alta, todo se lee de arriba a abajo | Media |
| Alineación con el experimento del curso | Es el profile asignado | Se desvía del profile |

**Por qué no la elegimos todavía:** el profile asignado es la hipótesis inicial del experimento y es suficiente para cumplir el SRS si se mitigan los riesgos. **Cuándo la adoptaríamos:** si en la revisión del Day 2 o durante Week 2 encontramos lógica de transición o creación de History Events duplicada en más de un controller.

Otra alternativa más débil: un `ReservationService` central (Profile B). Lo descartamos porque agrega una capa sin resolver nada que la alternativa de domain methods no resuelva mejor.

## Consecuencias

**Positivas:** código directo y fácil de seguir; las pruebas de integración verifican el comportamiento real (HTTP + auth + base de datos); la invariante de concurrencia no depende del código de la aplicación.

**Negativas / riesgos:** controllers más largos; lógica parecida en cancel/pickup/return; las pruebas de integración son más lentas y necesitan Docker en CI; el índice parcial depende del proveedor (PostgreSQL, SQL Server y SQLite lo soportan; hay que confirmarlo con el proveedor aprobado).

## Verificación planificada

IT-RES-03 (concurrencia), IT-RES-08 (matriz de transiciones ilegales), IT-RES-09 (falla forzada de persistencia), IT-RES-04 (propiedad), UT-LIFE-01 (tabla de transiciones). Ver `docs/rtm.md`.

## Historial de revisiones

| Fecha | Cambio | Motivo (hallazgo) |
|---|---|---|
| 2026-11-02 | Versión original propuesta | |
| 2026-11-30 | **Corrección del discurso de concurrencia (no cambia el código).** La pantalla vieja la detecta `ReservationTransitions` (el estado actual ya no permite la acción → 409); `Version` (`xmin`) solo detecta la carrera real en la que dos peticiones leyeron el mismo estado. Ambas dan 409 sin evento. | H-02 (Week 2); IT-RES-08, IT-RES-08b |
| 2026-11-30 | **AC-10 se prueba con *fault injection* en PostgreSQL** (`CHECK … NOT VALID` sobre el historial), no con un interceptor de EF Core: así se prueba el rollback real de la BD. | H-05 (Week 2); IT-RES-09 |
| 2026-11-30 | **Se cumplió el disparador de la alternativa** (lógica de transición + History Event repetida en `ReservationsController.Cancel` y `StaffReservationsController.Transition`). Se resolvió **dentro del helper ya permitido**: `ReservationTransitions.Apply(reserva, acción, rol, actor, hora)` valida la transición, cambia el estado y devuelve el History Event; `CreatedEvent(...)` arma el evento de creación. Sigue siendo una función pura (UT-LIFE-02). Los controllers siguen siendo los manejadores del caso de uso: cargan con su filtro de autorización (BR-AUT-002), agregan el evento y guardan ambos en un solo `SaveChanges`. **No se movió la lógica a la entidad** para no salir del Profile A ni agregar abstracciones nuevas (CLAUDE.md). La decisión 2 (dos helpers y nada más) se mantiene. | H-03 (Week 2), S-01; commit `cbe716e` |
| 2026-11-30 | **`ReservationMapping` (propuesta, pendiente de aprobación del equipo):** se acepta como tercer helper compartido porque solo proyecta entidades a DTOs (sin reglas ni acceso a datos). Si el equipo no lo aprueba, se duplica la proyección en cada controller. | H-07 (Week 2), S-07 |
| 2026-11-30 | El esquema se versiona con migraciones de EF Core (ver ADR-003). | H-06 (Week 2) |
| 2026-12-07 | **Filtro de propiedad en un solo lugar:** `CurrentUser.OwnedBy(User)` dentro del helper `CurrentUser` ya permitido; toda consulta de reservas de Student pasa por él y UT-ARCH-01 lo vigila (ver ADR-005). | Feedback del Day 6 |
| 2026-12-07 | Límites de intentos con contador en PostgreSQL (`Auth/RateLimits.cs`), infraestructura como el filtro de antiforgery (ver ADR-006). | Feedback del Day 6, H7-09 |

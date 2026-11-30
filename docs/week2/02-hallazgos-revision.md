# Hallazgos de la revisión (Week 2: Day 3 → Day 5)

**Grupo 1** · Profile A · Responsable de notas: **Fernando** · Revisa: **Diego**

> **Cómo leer este reporte.** La sección A recoge hallazgos de la revisión interna, cada uno con su evidencia (run, commit o archivo). La sección D es para los comentarios del **profesor y de otros grupos en el Day 4**; el repositorio no tiene esas notas, así que **no se inventaron**.

## A. Hallazgos

| # | Hallazgo | Evidencia | Requisito | Severidad | Acción | Estado |
|---|---|---|---|---|---|---|
| H-01 | La cookie copiada antes del logout queda inválida, como se diseñó. | IT-AUT-02 y E2E-02 pasaron (run 44757739038) | FR-AUT-002 | — | Ninguna; confirma la decisión del Day 1 | Cerrado |
| H-02 | En el Day 2 explicamos que `Version` detecta "pantallas viejas". En el código, la pantalla vieja la detecta `ReservationTransitions` y `xmin` detecta solo la carrera real. | `docs/week2/01-implementacion.md` §2; IT-RES-08 y IT-RES-08b | BR-RES-006 | Media | Corregir el discurso y ADR-001 (fila propuesta) | Fila propuesta |
| H-03 | **Duplicación**: cargar, validar transición, cambiar estado, crear evento, guardar y traducir el error de concurrencia está en dos controllers. Es el disparador escrito en ADR-001. | `ReservationsController.Cancel`, `StaffReservationsController.Transition` (S-01) | BR-RES-003/004 | Media | Decidir: domain methods o justificar (W2-5 §4) | **Pendiente del equipo** |
| H-04 | La presentación del Day 2 decía que se usaría **Supabase Auth**. Contradice el SRS (cookie de ASP.NET Core) y ADR-002. | Deck de Week 1 del equipo | FR-AUT-001, BR-AUT-001 | Alta | Corregido en el deck del Sprint 2; el código no usa Supabase Auth | Cerrado |
| H-05 | El plan de AC-10 (interceptor de EF Core) no probaba el rollback en PostgreSQL. | `ConcurrencyAndAtomicityTests` (IT-RES-09) | BR-RES-004, AC-10 | Media | Cambiado a *fault injection* con `CHECK … NOT VALID` | Cerrado; fila de ADR propuesta |
| H-06 | **No hay migraciones** de EF Core; el RTM inicial decía "Migración EF". | `Data/DatabaseInitializer.cs` (S-03) | DR-005 | Media | ADR-003 propuesto; migraciones antes de DEP-01 | Abierto |
| H-07 | `ReservationMapping` es un helper compartido que ADR-001 no lista. | `Contracts/ReservationMapping.cs` (S-07) | — | Baja | Aprobar como helper sin reglas o duplicar | **Pendiente del equipo** |
| H-08 | El deck de Week 2 decía "60 casos" en UT-LIFE-01; son 48 combinaciones (4 × 3 × 4) más 5 casos = 53. | `ReservationTransitionsTests.cs`; 76 = 53 + 23 | NFR-TEST-001 | Baja | Slide 9 y notas del deck de Week 2 corregidas (53 casos); el deck del Sprint 2 ya decía 53 | Cerrado |
| H-09 | Los roles en `docs/week1/00-registro…` y las letras del RTM estaban invertidos (Luis es Backend, Fernando es Frontend + QA). | PR #3 | NFR-TRC-001 | Baja | PR #3 merged el 20 nov 2026 (`db73511`) | Cerrado |
| H-10 | Primer run de CI: **20 pruebas fallaron** (500 en todo POST con body) por `[Required]` en propiedades de un `record`. | Run 42524265799 (`42e78c6`) | FR-ERR-001 | Alta | Fix en `a5da6fd`; 76/76 desde entonces | Cerrado |
| H-11 | `ci.yml` tenía escrita la contraseña del PostgreSQL desechable del job de E2E (`POSTGRES_PASSWORD`). No protege datos reales, pero rompe la regla "sin contraseñas en el repo". | `.github/workflows/ci.yml:78` | NFR-SEC-002 | Baja | El contenedor de CI usa `POSTGRES_HOST_AUTH_METHOD: trust` y la cadena de conexión no lleva contraseña (PR #4) | Corregido (PR #4) |
| H-12 | El README de `main` estaba desactualizado: decía que el PR #1 está "en revisión" y que "E2E no corre en CI". | `README.md` en `b9c8c31` | NFR-DOC-001 | Baja | Frases corregidas (PR #4) | Corregido (PR #4) |
| H-13 | El RTM del repo marcaba BR-RES-007 como "Pass (UI)", pero MAN-UI-02 (respuesta perdida en el navegador) nunca se ejecutó: era un claim de más. | `docs/rtm.md` | BR-RES-007, NFR-TRC-001 | Media | Cambiado a **Parcial** (PR #4) | Corregido (PR #4) |
| H-14 | Texto desactualizado en el repo: el catálogo del RTM describía IT-RES-09 con un interceptor, DR-001/DR-005 decían "migración", FR-ERR-002 decía "E2E-02 no ejecutado" y el doc de Week 2 decía que E2E no corría en CI. | `docs/rtm.md`, `docs/week2/01-implementacion.md` | NFR-TRC-001, NFR-DOC-001 | Baja | Texto alineado con el código (PR #4) | Corregido (PR #4) |
| H-15 | `docs/week1/03-hallazgos-revision.md` seguía siendo la plantilla vacía. | Repo | NFR-TRC-001 | Baja | Llenado con los hallazgos internos; la sección del Day 2 queda para el equipo (PR #4) | Corregido (PR #4) |

## B. Smells y trade-offs del código

| # | Smell / trade-off | Dónde | Impacto | Propuesta |
|---|---|---|---|---|
| S-01 | Lógica de transición + History Event repetida en dos controllers | Controllers | Las reglas pueden divergir | Ver H-03 |
| S-02 | Controllers largos (`Create` ≈ 60 líneas) con `DbContext` directo | `ReservationsController` | Más difícil de leer y de probar sin HTTP | Aceptado por Profile A; lo cubren las pruebas de integración |
| S-03 | Sin migraciones | `DatabaseInitializer` | Cambios de modelo no se aplican a una BD existente | ADR-003 |
| S-04 | `OnValidatePrincipal` consulta la BD en **cada** request autenticado | `Program.cs` | 1 consulta extra por request | Aceptado (es lo que cumple FR-AUT-002); medir en PERF-01 |
| S-05 | El chequeo previo de disponibilidad repite lo que hace el índice | `ReservationsController.Create` | Falsa seguridad si alguien quita el índice | Mantener por el mensaje; IT-RES-03b lo protege |
| S-06 | Login también exige CSRF | `RequireAntiforgeryFilter` | Un paso extra para clientes | Aceptado: evita *login CSRF* |
| S-07 | `ReservationMapping` compartido | `Contracts/` | Pieza no listada en ADR-001 | Ver H-07 |
| S-08 | E2E necesita una BD recién sembrada | `e2e/` | Correrlo dos veces seguidas en local falla | Resuelto en CI (BD nueva por run); en local, `--reset` |
| S-09 | PERF-01 sin script | — | NFR-PERF-001 sin verificar | Seed de 50 items / 100 reservas y medición |
| S-10 | Accesibilidad revisada solo en el código | `client/` | NFR-USAB-001 sin evidencia | MAN-A11Y-01 con teclado |

## C. Gaps de evidencia (claims que todavía no se pueden hacer)

| Claim | Por qué no se puede decir todavía | Qué falta |
|---|---|---|
| "El sistema está desplegado" | No hay despliegue; Q-01 sin respuesta | Aprobación + DEP-01 (AC-15) |
| "Cumple el rendimiento" | No se midió | PERF-01 (AC-16) |
| "Es accesible y muestra loading/empty/failure" | Solo revisión de código y E2E del camino feliz | MAN-UI-01, MAN-A11Y-01 (AC-01, AC-11 parciales) |
| "El UI maneja una respuesta perdida" | Solo la prueba unitaria del cliente HTTP | MAN-UI-02 |
| "CI detecta una falla" | Hay una falla real (H-10), pero no la prueba deliberada que pide el RTM | CI-02 (AC-14) |
| "Otra persona puede correrlo con el README" | Los scripts pasan en CI, pero nadie de fuera lo ha seguido | DOC-01 (AC-13) |
| "La concurrencia está garantizada" | Sí para el índice (IT-RES-03b, determinista); las pruebas de carrera dependen del timing y se corrieron pocas veces | Repetir la suite varias veces antes de la defensa |
| "Funciona en Supabase" | Nunca se probó contra Supabase (y por regla no sería evidencia) | Solo relevante si se aprueba ADR-002 |

## D. Comentarios del Day 4 (profesor y otros grupos)

> **Pendiente de completar por el equipo.** Anotar quién lo dijo, qué dijo y qué se hizo. Después: corregir, volver a correr las pruebas negativas y de regresión, y actualizar el RTM para el Day 5.

| # | Quién | Comentario | Requisito | Acción | Re-run (run y SHA) |
|---|---|---|---|---|---|
| D4-01 | | | | | |
| D4-02 | | | | | |
| D4-03 | | | | | |

# Discusión de arquitectura (Day 5): Profile A real vs. los seis profiles

**Grupo 1** · Profile asignado: **A** (controller-centered / handler logic / API-integration test emphasis) · Base: ADR-001, ADR-002, ADR-003 y el código de la rama `week5/day5-hardening`.

> Objetivo del Day 5: comparar la implementación **real** con los seis profiles y decidir si las decisiones originales siguen siendo apropiadas. Todo lo que se afirma aquí apunta a código o a pruebas.

## 1. Cómo quedó la arquitectura

```mermaid
flowchart LR
    subgraph Browser["Navegador"]
        UI["SPA React + TS<br/>apiClient: cookie + X-CSRF-TOKEN,<br/>timeout, 1 reintento solo en GET"]
    end
    subgraph Host["Un solo origen (proxy / rewrites, ADR-002)"]
        FE["Build estático del SPA<br/>CSP + cabeceras"]
        subgraph API["API ASP.NET Core 8 (Profile A)"]
            MW["Middleware: cabeceras de seguridad, ProblemDetails,<br/>cookie auth + SecurityStamp, antiforgery"]
            AC["AuthController"]
            EC["EquipmentController"]
            RC["ReservationsController<br/>[Authorize(Student)]"]
            SC["StaffReservationsController<br/>[Authorize(Staff)]"]
            OPS["/api/health · /api/version"]
            LT["ReservationTransitions<br/>TryTransition · Apply · CreatedEvent"]
            CU["CurrentUser"]
            MAP["ReservationMapping<br/>(solo proyección, H-07)"]
            CTX["CeldDbContext + migraciones (ADR-003)"]
        end
    end
    DB[("PostgreSQL 16 · schema celd<br/>índice único parcial · xmin")]
    UI -- "/*" --> FE
    UI -- "/api/*" --> MW
    MW --> AC & EC & RC & SC & OPS
    RC & SC --> LT & CU & MAP
    AC & EC & RC & SC & OPS --> CTX --> DB
```

Cada caso de uso vive en **una acción de controller** que se lee de arriba a abajo: autorizar (atributo + filtro por dueño), cargar, decidir con `ReservationTransitions`, agregar el History Event, guardar en un solo `SaveChanges`, traducir errores a ProblemDetails.

## 2. Comparación con los seis profiles

| Criterio | **A — nuestra implementación** | B — servicio central | C — repositorios genéricos | D — módulos por feature | E — entidad/CRUD + comandos | F — handlers mínimos |
|---|---|---|---|---|---|---|
| Responsabilidades | Controller = caso de uso completo. Helpers solo para lo que se repetiría: identidad (`CurrentUser`) y reglas de transición (`ReservationTransitions`). | Un `ReservationService` con todos los casos de uso; controllers delgados. | Capas Controller → Service → `IRepository<T>`; cada capa con contrato. | Carpeta por feature (Reserve, Cancel, Pickup…) con su handler y su DTO. | La entidad `Reservation` tiene `Cancel()`, `RecordPickup()`… y crea su evento. | Endpoints mínimos que hacen todo en línea. |
| Dependencias | Controller → `DbContext` directo. 1 salto. | Controller → Service → `DbContext`. | 3 saltos + interfaces. | Endpoint → handler → `DbContext`. | Controller → entidad (+ `DbContext` para cargar/guardar). | Endpoint → `DbContext`. |
| Separación de intereses | HTTP, autorización y persistencia juntos en la acción; **la regla de negocio aparte** (`ReservationTransitions`). | Separa HTTP de negocio. | La más separada, a costa de indirección. | Separa por feature, no por capa. | Negocio en el dominio. | Casi ninguna. |
| Cohesión | Alta por caso de uso (todo Cancel está en `Cancel`). | Alta por dominio (todo en el servicio). | Baja: un caso de uso queda repartido en 3 archivos. | Alta por feature. | Alta en la entidad. | Alta pero sin estructura. |
| Acoplamiento | Al `DbContext` y a EF Core. Aceptado: el SRS fija EF Core + PostgreSQL. | Igual, detrás del servicio. | Bajo hacia EF, pero los repositorios genéricos esconden lo que necesitamos de PostgreSQL (índice parcial, `xmin`, `23505`). | Al `DbContext` por feature. | Entidad acoplada al historial; el controller a EF. | Al `DbContext`. |
| Abstracciones | 2 helpers + 1 de proyección (propuesto, H-07). Sin capa de servicios ni repositorios (CLAUDE.md). | 1 servicio. | Muchas (interfaces por capa). | Pocas, por feature. | Métodos de dominio. | Ninguna. |
| Lógica de negocio | Reglas de transición **en un solo lugar** (`ReservationTransitions`: tabla + `Apply`), ejecutadas desde 3 acciones. Antes de H-03 cada acción armaba el evento a mano. | En el servicio. | En servicios. | En cada handler (riesgo de duplicar). | En la entidad (un solo lugar). | Dispersa. |
| Autorización | `[Authorize(Roles=…)]` a nivel de clase + filtro `StudentId == sesión` en cada consulta (404 si es ajena). Identidad solo de la cookie. | Igual en controllers o duplicada en el servicio. | Igual. | Por handler. | Igual; la entidad recibe el rol. | Por endpoint (fácil olvidarla). |
| Concurrencia | **La BD es la garantía:** índice único parcial (BR-RES-002) y `xmin` (BR-RES-006). El código solo traduce los errores a 409. Igual en cualquier profile. | Igual. | Riesgo: el repositorio genérico tiende a ocultar el `23505` y el `xmin`. | Igual. | Igual. | Igual. |
| Transiciones del ciclo de vida | `ReservationTransitions.TryTransition` (tabla de 3 legales) + `Apply` (cambia estado y crea evento). Prueba de la matriz completa (UT-LIFE-01/02). | Métodos del servicio. | Métodos de servicio. | Un handler por transición. | Métodos de la entidad. | `if` en cada endpoint. |
| Transacciones | Un `SaveChanges` por acción = una transacción (estado + evento). Probado con falla real de PostgreSQL (IT-RES-09). | Igual, en el servicio. | Necesita *unit of work* explícito para no partir la transacción entre repositorios. | Igual por handler. | Igual. | Igual. |
| Testabilidad | **Integración HTTP + PostgreSQL real** (Testcontainers) como prueba principal; unit tests solo de la parte pura (transiciones). Más lentas, pero prueban lo que el SRS pide. | Unit tests del servicio con dobles; riesgo de *mocks* que no se portan como PostgreSQL. | Pruebas de contrato por capa; muchos dobles. | Integración por feature. | Unit tests de la entidad sin BD (rápidos). | Casi solo integración / E2E. |
| Mantenibilidad | Fácil de leer para un equipo de 3; riesgo de controllers largos (S-02) y de duplicar reglas (mitigado con H-03). | Buena; el servicio crece mucho. | Costosa para un producto de 5 casos de uso. | Buena si las features no comparten reglas (aquí sí comparten). | Buena; mezcla dominio y persistencia en la entidad. | Se degrada rápido. |

## 3. Cómo evolucionó (y por qué)

| Momento | Cambio | Motivo | Dónde quedó escrito |
|---|---|---|---|
| Day 1 | Profile A con 2 helpers; garantía de concurrencia en la BD; un `SaveChanges` | Decisión inicial | ADR-001 |
| Day 2 → 3 | Logout rota `SecurityStamp`; pruebas con PostgreSQL real, nunca InMemory | H-01, H-03 (Week 1) | ADR-001, `docs/week1/03-hallazgos-revision.md` |
| Week 2 | `xmin` detecta solo la carrera real; la pantalla vieja la detecta la tabla de transiciones. AC-10 con falla real de PostgreSQL | H-02, H-05 (Week 2) | ADR-001 (historial, Day 5) |
| Day 5 | **Se cumplió el disparador de la alternativa** (duplicación en 2 controllers). Se resolvió con `ReservationTransitions.Apply` dentro del helper permitido, sin mover la lógica a la entidad | H-03 (Week 2) | ADR-001 (historial) |
| Day 5 | Esquema con migraciones de EF Core | H-06 (Week 2) | ADR-003 |
| Day 5 | `/api/health`, `/api/version`, cabeceras, límites, imagen sin root | Hardening | `docs/week5/02-hardening.md` |

## 4. ¿Siguen siendo apropiadas las decisiones originales?

| Decisión de ADR-001 | ¿Sigue? | Por qué |
|---|---|---|
| 1. Controllers como manejadores del caso de uso | **Sí** | Cinco casos de uso, tres personas: leer una acción de arriba a abajo es lo más fácil de defender. Las pruebas de integración cubren cada acción por HTTP. |
| 2. Solo dos helpers | **Sí, con un tercero propuesto** | `Apply` vive en `ReservationTransitions`, así que no se agregó un helper. `ReservationMapping` (solo proyección) queda para aprobación (H-07). |
| 3. La BD garantiza la concurrencia | **Sí** | Es la única decisión que no depende del profile; IT-RES-03b la prueba de forma determinista. |
| 4. Concurrency token | **Sí, explicada mejor** | `xmin` cubre la carrera real; la pantalla vieja la cubre la tabla de transiciones (H-02). |
| 5. Un `SaveChanges` | **Sí** | `Apply` devuelve el evento y el controller lo guarda junto con el estado; la atomicidad no cambió (IT-RES-09). |
| Alternativa: domain methods | **No se adopta todavía** | El disparador se cumplió, pero el problema real (duplicación) se resolvió sin salir del profile. Se adoptaría si aparece una cuarta transición o reglas que dependan de más estado de la entidad. |

**Qué haríamos distinto si empezáramos hoy:** poner `Apply` desde el Day 1 (la duplicación era predecible con tres transiciones) y crear la migración inicial desde la primera versión del modelo, en vez de `GenerateCreateScript()`.

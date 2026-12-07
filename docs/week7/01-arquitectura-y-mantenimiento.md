# Arquitectura original contra final, integración y mantenimiento (Day 7)

**Grupo 1** · Profile A (controller-centered / handler logic / API-integration test emphasis) · ADRs: [001](../adr/ADR-001-arquitectura-inicial-perfil-a.md), [002](../adr/ADR-002-despliegue-vercel-supabase.md), [003](../adr/ADR-003-migraciones-ef-core.md), [004](../adr/ADR-004-hardening-limites-y-sesion.md)

## 1. Arquitectura original (Day 1, 2 nov 2026)

Fuente: [`docs/week1/01-arquitectura.md`](../week1/01-arquitectura.md) y [`docs/diagrams/arquitectura.mmd`](../diagrams/arquitectura.mmd). Era una **propuesta**, sin código.

```mermaid
flowchart LR
    UI["SPA React + TS<br/>apiClient: cookie + CSRF"] -- "/api/*" --> MW["Middleware<br/>cookie + SecurityStamp<br/>antiforgery · ProblemDetails"]
    MW --> AC["AuthController"] & EC["EquipmentController"] & RC["ReservationsController<br/>(Student)"] & SC["StaffReservationsController<br/>(Staff)"]
    RC & SC --> LT["ReservationTransitions<br/>solo la tabla de legales"]
    RC & SC --> CU["CurrentUser"]
    AC & EC & RC & SC --> CTX["CeldDbContext<br/>esquema con GenerateCreateScript"]
    CTX --> DB[("PostgreSQL · schema celd<br/>índice único parcial · Version")]
```

## 2. Arquitectura final (release del Day 7)

Lo que está en **naranja** cambió o se agregó después del Day 1.

```mermaid
flowchart LR
    UI["SPA React + TS<br/>apiClient: cookie + CSRF,<br/>timeout, 1 reintento solo en GET,<br/>verifica si no hubo respuesta"] -- "/api/* (mismo origen, rewrites de Vercel)" --> SEC
    subgraph API["API ASP.NET Core 8 · container en Vercel"]
        SEC["Cabeceras de seguridad + CSP,<br/>límite de body 64 KB"]:::nuevo
        MW["Cookie auth: SecurityStamp<br/>+ vida máxima 8 h · antiforgery"]
        RL["Rate limiter<br/>login por IP · reservas por usuario"]:::nuevo
        AC["AuthController<br/>login sin diferencia de tiempos"] 
        EC["EquipmentController"]
        RC["ReservationsController (Student)"]
        SC["StaffReservationsController (Staff)"]
        OPS["/api/health · /api/version"]:::nuevo
        LT["ReservationTransitions<br/>tabla + Apply + CreatedEvent"]:::nuevo
        CU["CurrentUser"]
        MAP["ReservationMapping<br/>(solo proyección, H-07)"]:::nuevo
        CTX["CeldDbContext<br/>+ migraciones EF Core (ADR-003)<br/>+ llaves de Data Protection"]:::nuevo
        SEC --> MW --> RL --> AC & EC & RC & SC
        RC & SC --> LT & CU & MAP
        AC & EC & RC & SC & OPS --> CTX
    end
    CTX -- "transaction pooler" --> DB[("Supabase PostgreSQL 16 · schema celd<br/>índice único parcial · xmin")]
    classDef nuevo fill:#EF6C01,color:#031627,stroke:#031627
```

### Qué cambió y por qué

| Cambio | Por qué (hallazgo) | Registro |
|---|---|---|
| `ReservationTransitions.Apply` y `CreatedEvent`: el helper arma el History Event, no cada controller | Se cumplió el disparador de ADR-001: la misma lógica estaba en dos controllers (H-03) | ADR-001, historial 30 nov |
| `Version` se mapea a `xmin` de PostgreSQL y se explicó mejor | La pantalla vieja la detecta la tabla de transiciones; `xmin` solo la carrera real (H-02) | ADR-001 |
| Migraciones de EF Core con baseline | Sin migraciones no se podía cambiar el esquema en producción sin perder datos (H-06) | ADR-003 |
| Llaves de Data Protection en la BD | En Vercel hay varias instancias; una cookie emitida por una daba 401 en otra (H5-09) | Day 5 |
| Transaction pooler de Supabase | El session pooler admite 15 clientes y se agotaba (H5-10) | Day 5 |
| `/api/health`, `/api/version`, cabeceras, límite de body, imagen sin root | Hardening del Day 5 | [`week5/02-hardening.md`](../week5/02-hardening.md) |
| Rate limiter, login sin diferencia de tiempos, vida máxima de sesión, 429 `rate-limited` | Revisión de vacíos del Day 6/7 (H6-14 a H6-16) | ADR-004 |
| `ReservationMapping` (proyección de entidades a DTOs) | Evitar copiar la proyección en 2 controllers (H-07) | ADR-001, **pendiente de aprobación del equipo** |

### Qué **no** cambió (y por qué sigue bien)

- **Cada caso de uso sigue en una acción de controller.** No hay capa de servicios ni repositorios. Con 5 casos de uso y 3 personas, leer una acción de arriba a abajo es lo más fácil de defender y de probar por HTTP.
- **La base de datos sigue siendo la garantía de concurrencia** (índice único parcial y `xmin`). El código solo traduce el error a 409.
- **Un solo `SaveChanges` por acción** para estado + evento.
- **No se adoptaron domain methods** (la alternativa de ADR-001): el problema real (duplicación) se resolvió dentro del helper permitido. Se adoptarían con una 4.ª transición, por ejemplo la expiración de CR-02.

### Comparación de *trade-offs*

| Ganamos | Pagamos |
|---|---|
| Un caso de uso se lee completo en un archivo (alta cohesión por caso de uso) | Controllers acoplados a EF Core (aceptado: el SRS fija EF Core + PostgreSQL) |
| Las reglas que no pueden duplicarse están en un solo lugar (`ReservationTransitions`, `CurrentUser`) | La acción mezcla HTTP, autorización y persistencia |
| Las pruebas de integración ejercitan exactamente lo que el SRS pide (HTTP + cookie + PostgreSQL) | Más lentas y necesitan Docker; la lógica pura solo se prueba unitariamente en las transiciones |
| Sin interfaces de más: 1 492 líneas de C# en el API (sin migraciones) | Si el producto crece, `ReservationsController` (164 líneas) será lo primero en partirse |

## 3. Separación de intereses, cohesión y acoplamiento en el código

Para mostrar en la defensa:

| Qué mostrar | Archivo | Qué demuestra |
|---|---|---|
| Un caso de uso completo, de arriba a abajo | [`ReservationsController.Create`](../../server/Celd.Api/Controllers/ReservationsController.cs) (líneas 26–99) | Cohesión: identidad → existe → disponible → crear → evento → un `SaveChanges` → 409 si la BD escogió otro ganador |
| La regla de negocio aislada | [`ReservationTransitions`](../../server/Celd.Api/Domain/ReservationTransitions.cs) (tabla `Legal`, línea 38; `Apply`, línea 84) | Una sola fuente de verdad para las 3 transiciones; la usan `Cancel` y `StaffReservationsController.Transition` |
| Identidad solo de la sesión | [`CurrentUser`](../../server/Celd.Api/Auth/CurrentUser.cs) | Ningún DTO trae `studentId` ni `role` (BR-AUT-001) |
| La garantía en la BD | [`CeldDbContext`](../../server/Celd.Api/Data/CeldDbContext.cs) (líneas 102–108) | Índice único parcial y `xmin`: el acoplamiento a PostgreSQL es **a propósito** |
| Infraestructura, no casos de uso | [`RateLimits`](../../server/Celd.Api/Auth/RateLimits.cs), [`RequireAntiforgeryFilter`](../../server/Celd.Api/Auth/RequireAntiforgeryFilter.cs) | Se agrega seguridad transversal sin tocar las acciones (un atributo) |

## 4. Integración de punta a punta: reservar un item (UC-002)

```mermaid
sequenceDiagram
    autonumber
    actor S as Student
    participant UI as SPA (reserve.ts + apiClient)
    participant V as Vercel (rewrites /api/*)
    participant MW as Middleware del API
    participant RC as ReservationsController.Create
    participant DB as PostgreSQL (Supabase)
    S->>UI: clic en "Reservar"
    UI->>V: POST /api/reservations {equipmentItemId}<br/>cookie HttpOnly + X-CSRF-TOKEN
    V->>MW: mismo origen
    MW->>DB: ¿SecurityStamp de la cookie = BD? (y sesión < 8 h)
    MW->>MW: antiforgery válido · rol Student · rate limit por usuario
    MW->>RC: request autorizado
    RC->>RC: studentId = CurrentUser.Id(User) (nunca del body)
    RC->>DB: ¿existe el item? ¿tiene reserva activa? (solo para el mensaje)
    RC->>DB: INSERT reserva + INSERT History Event (un SaveChanges = 1 transacción)
    alt el índice único parcial lo acepta
        DB-->>RC: OK
        RC-->>UI: 201 Created + detalle
        UI-->>S: "Reservaste …" + enlace a Mis reservas
    else otra persona ganó la carrera (23505)
        DB-->>RC: unique_violation
        RC-->>UI: 409 ProblemDetails type=conflict
        UI-->>S: "El item acaba de ser reservado por otra persona."
    else no llega respuesta (red o timeout)
        UI->>V: GET /api/reservations/mine
        UI-->>S: "La reserva sí quedó hecha" o "no se completó"
    end
```

**Qué mostrar en las herramientas de desarrollo del navegador:**
- Pestaña *Network*, petición `POST /api/reservations`, cabeceras: `X-CSRF-TOKEN` presente (no mostrar su valor), `Content-Type: application/json`.
- El body solo trae `equipmentItemId`, sin `studentId`.
- Respuesta `201` con `status: "Reserved"`; con el item ocupado, `409` con `type` y `title`.
- Cabeceras de respuesta: `Cache-Control: no-store`, `Content-Security-Policy`, `Cross-Origin-Resource-Policy`.
- **No abrir** la pestaña *Application → Cookies* ni copiar cabeceras `Cookie` en pantalla: ahí está la sesión.

## 5. Verificación de reproducibilidad del Day 7

Clon anónimo desde GitHub en una carpeta nueva del commit `ae2badf` (6 dic 2026), siguiendo el README §7–§8. Lo ejecutó Claude, no una persona del equipo.

| Paso | Comando | Resultado |
|---|---|---|
| Clonar | `git clone https://github.com/diegoaguayooo/celd.git` (sin credenciales) | OK: el repo es público |
| SPA | `npm ci`, `npm run typecheck`, `npx vitest run`, `npm run build` (Node 24) | OK: Vitest **25/25**, build en 0.4 s |
| E2E | `npm ci` y `npx tsc --noEmit` de los specs | OK |
| API | `dotnet build` y pruebas | **No se pudo correr en esta Mac:** el SDK instalado es x64 y Rosetta no está activo (`bad CPU type in executable`). Es un problema de la máquina, no del repo |

El API sí compila y pasa sus pruebas en un entorno limpio: el CI del mismo commit corre en un runner nuevo de GitHub (Ubuntu 24.04, .NET 8 fijado por `global.json`), con `dotnet build`, 147/147 pruebas con PostgreSQL 16 en Testcontainers y los scripts `run-local` en Linux y Windows ([run 47379626427](https://github.com/diegoaguayooo/celd/actions/runs/47379626427)). **Antes de la entrega, una persona del equipo debe repetir el clon en su máquina** con Docker y el .NET 8 SDK nativo.

## 6. Mantenibilidad: evaluación

| Aspecto | Cómo ayuda | Debilidad |
|---|---|---|
| Arquitectura | 4 controllers, 3 helpers pequeños, 1 `DbContext`. Una regla de negocio vive en un solo lugar | Controllers acoplados a EF Core; sin capa para cambiar de proveedor (no hace falta: el SRS lo fija) |
| Pruebas | 147 del API con PostgreSQL real, 25 Vitest, 10 E2E, PERF-01. Cada prueba lleva su ID y el RTM las liga a requisitos | Las de integración tardan unos 2 min y necesitan Docker |
| CI/CD | Cada PR corre build, gates de vulnerabilidades y migraciones, todas las pruebas, imagen Docker y scripts `run-local` en Linux y Windows. Resultados guardados por SHA | El job `deploy` se omite (sin secretos de Vercel): los releases se despliegan a mano con la CLI. Sin *branch protection* |
| Documentación | README con 13 secciones, contrato del API, BD, operaciones, 4 ADRs, RTM, findings por semana | Mucho documento histórico: hay que mantener al día la nota "Evidencia vigente" del RTM en cada release |
| Configuración | `.env.example`, variables por entorno, fail fast si falta algo crítico | Las variables de Vercel se cambian a mano |

## 7. Cómo se haría un cambio futuro representativo: activar CR-02 (vencimiento de reservas)

Si el profesor aprueba CR-02 ([`week6/03-change-requests.md`](../week6/03-change-requests.md)), el cambio es acotado:

1. **SRS y RTM primero:** versión 1.2 con BR-RES-010/011; filas nuevas en el RTM con "No ejecutado".
2. **Datos:** `Reservation.PickupDeadlineUtc` y `DueAtUtc` en [`Entities.cs`](../../server/Celd.Api/Data/Entities.cs), y una migración nueva (`dotnet ef migrations add AddReservationDeadlines`). El gate de CI falla si se olvida.
3. **Regla:** una fila nueva en la tabla `Legal` de [`ReservationTransitions`](../../server/Celd.Api/Domain/ReservationTransitions.cs): `(Reserved, Expire) → Cancelled`, rol `System`. Es la **4.ª transición**: el disparador para pasar a domain methods (ADR-001), así que va con un ADR-005.
4. **Dónde se aplica:** al leer o reservar, dentro de la misma transacción de la acción (*lazy*), porque Vercel no tiene procesos en segundo plano.
5. **Pruebas:** UT-LIFE-01 crece sola (recorre la tabla); IT nuevas con reloj inyectable y PostgreSQL real; E2E solo para el aviso "Atrasado".
6. **Despliegue:** PR → CI verde → merge → `vercel deploy` del SHA → DEP-01 → evidencia en el RTM.

El cambio **más pequeño** posible, activar CR-01, no toca código: `Reservations__MaxActivePerStudent=3` en Vercel, redespliegue y DEP-01. Ya está probado con IT-RES-12/12b.

## 8. Deuda técnica y riesgos que quedan

| Deuda | Por qué existe | Costo futuro | Propuesta |
|---|---|---|---|
| Rate limit por instancia | Un límite distribuido necesita Redis o escrituras en la BD (ADR-004) | Con N instancias, el tope real es N × 20 | Tabla en PostgreSQL o el firewall de Vercel si el tráfico crece |
| Listas de reservas sin paginar en el servidor | Cambiaría el contrato del API y de la SPA | Con miles de reservas, `mine` y la cola se vuelven lentas | Paginación por cursor en `Mine` y en la cola |
| Reservas `Reserved` no vencen | El SRS lo deja fuera de alcance (§1.2) | Un item puede quedar bloqueado | CR-02 |
| Sin *branch protection* ni deploy automático | Faltan permisos de admin y secretos | Un merge con CI rojo o un release sin verificar dependen de la disciplina | Activar ambos (Diego) |
| `ReservationMapping` sin aprobación formal | Decisión del equipo pendiente (H-07) | Una abstracción no registrada contradice CLAUDE.md | Aprobar con una fila en ADR-001 o eliminarla |
| Respaldo y restauración ensayados solo en local | Plan gratis de Supabase | Recuperación más lenta | Ensayo con un respaldo de producción antes de una migración |
| Vercel Container runtime en Beta | Destino aprobado (Q-01) | Cambios de la plataforma | Plan B en ADR-002: el mismo `Dockerfile` en Render o Azure |

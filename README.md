# CELD: Campus Equipment Lending Desk (Grupo 1)

Proyecto de COMP 3402, Software Engineering II. Aplicación web para que **estudiantes** busquen y reserven equipo del campus (cámaras, laptops, proyectores…) y el **personal del lending desk** registre el pickup y el return. Cada item se presta a una sola persona a la vez y cada cambio de estado queda en un historial con quién lo hizo y cuándo.

El documento que manda es el SRS: [`docs/srs/CELD-SRS-v1.1.1.md`](docs/srs/CELD-SRS-v1.1.1.md) con los cambios aprobados de la v1.2 ([`docs/srs/CELD-SRS-v1.2-cambios.md`](docs/srs/CELD-SRS-v1.2-cambios.md), CR-01 y CR-02). El estado de cada requisito, con su evidencia y el commit verificado, está en el RTM: [`docs/rtm.md`](docs/rtm.md).

| Miembro | Rol |
|---|---|
| Diego Aguayo | Project Manager |
| Fernando Colombo | Frontend + QA Lead |
| Luis Cátala | Backend Lead |

**Stack:** React 18 + TypeScript (Vite) · ASP.NET Core 8 Web API · EF Core 8 + PostgreSQL 16 · cookie auth + antiforgery (sin JWT) · GitHub Actions · Vercel + Supabase (ADR-002).

**Aplicación desplegada:** https://celd-grupo1.vercel.app · commit en producción: [`/api/version`](https://celd-grupo1.vercel.app/api/version) · salud: [`/api/health`](https://celd-grupo1.vercel.app/api/health). Las cuentas demo (`student1`, `student2`, `staff1`) de producción tienen contraseñas propias (4 palabras + 2 dígitos, p. ej. `pino-cacao-faro-trigo-47`) que el equipo entrega por un canal privado; nunca están en el repo. Destino aprobado por el profesor (Q-01, ADR-002).

**Presentación final (Day 7):** [docs/week7/CELD_Day7_Grupo1.pptx](https://github.com/diegoaguayooo/celd/blob/main/docs/week7/CELD_Day7_Grupo1.pptx) · Day 6: [docs/week6/CELD_Day6_Grupo1.pptx](https://github.com/diegoaguayooo/celd/blob/main/docs/week6/CELD_Day6_Grupo1.pptx)

**Release final y cambios por versión:** [`docs/release-notes.md`](docs/release-notes.md) · **Auditoría final de AC-01…AC-16:** [`docs/week7/00-auditoria-final.md`](docs/week7/00-auditoria-final.md)

---

## 1. Arrancar rápido (un comando)

| Sistema | Comando |
|---|---|
| Windows | doble clic en `correr-celd.cmd` (o `.\scripts\run-local.ps1`) |
| macOS / Linux | `scripts/run-local.sh` |

Levanta PostgreSQL, el API (http://localhost:5080) y la web (http://localhost:5173), genera contraseñas demo nuevas (4 palabras + 2 dígitos, p. ej. `pino-cacao-faro-trigo-47`) y te las muestra. **Son solo de tu máquina:** no sirven en producción, y las de producción no sirven en tu copia local (H6-08). Guía paso a paso y guion de prueba: [`docs/correr-local.md`](docs/correr-local.md).

## 2. Arquitectura

Profile A: cada caso de uso vive en una acción de controller; dos helpers compartidos (`CurrentUser`, `ReservationTransitions`); la base de datos garantiza la concurrencia. Detalle y comparación con los otros profiles: [`docs/week5/01-arquitectura-evolucion.md`](docs/week5/01-arquitectura-evolucion.md) · decisiones: [ADR-001](docs/adr/ADR-001-arquitectura-inicial-perfil-a.md) a [ADR-006](docs/adr/ADR-006-limite-de-intentos-compartido.md) en [`docs/adr/`](docs/adr/).

```mermaid
flowchart LR
    B["Navegador<br/>SPA React + TS"] -- "/*" --> FE["Build estático del SPA"]
    B -- "/api/* (mismo origen)" --> API
    subgraph API["API ASP.NET Core 8"]
        direction TB
        C["Auth · Equipment · Reservations (Student) · StaffReservations (Staff)"]
        H["CurrentUser · ReservationTransitions"]
        X["CeldDbContext + migraciones"]
        C --> H
        C --> X
    end
    X --> DB[("PostgreSQL 16 · schema celd<br/>índice único parcial: 1 reserva activa por item")]
```

**Ciclo de vida de una reserva** (solo estas tres transiciones son legales; cualquier otra responde 409):

```mermaid
stateDiagram-v2
    [*] --> Reserved: Reservar (Student) · item Available
    Reserved --> CheckedOut: Registrar pickup (Staff)
    Reserved --> Cancelled: Cancelar (Student dueño)
    CheckedOut --> Returned: Registrar return (Staff)
    Cancelled --> [*]: el item vuelve a Available
    Returned --> [*]: el item vuelve a Available
```

| Tema | Documento |
|---|---|
| Contrato del API (endpoints, errores, CSRF) | [`docs/api.md`](docs/api.md) |
| Base de datos (tablas, índices, seed, migraciones) | [`docs/base-de-datos.md`](docs/base-de-datos.md) |
| Configuración, despliegue, verificación, rollback, respaldos | [`docs/operaciones.md`](docs/operaciones.md) |
| Hardening de producción | [`docs/week5/02-hardening.md`](docs/week5/02-hardening.md), [ADR-004](docs/adr/ADR-004-hardening-limites-y-sesion.md), [revisión de vacíos](docs/week6/04-revision-vacios.md) |
| Decisiones del feedback del Day 6 | [ADR-005](docs/adr/ADR-005-filtro-de-propiedad-centralizado.md) (filtro de propiedad), [ADR-006](docs/adr/ADR-006-limite-de-intentos-compartido.md) (límite de intentos compartido), [hallazgos del Day 7](docs/week7/03-hallazgos-day7.md) §D–F |
| Arquitectura original contra final, secuencia de una reserva, deuda técnica | [`docs/week7/01-arquitectura-y-mantenimiento.md`](docs/week7/01-arquitectura-y-mantenimiento.md) |
| Uso de IA: qué se corrigió y qué decidió el equipo | [`docs/week7/02-registro-ia.md`](docs/week7/02-registro-ia.md) |
| Pruebas y evidencia | [`docs/week5/03-pruebas-y-evidencia.md`](docs/week5/03-pruebas-y-evidencia.md), [`docs/rtm.md`](docs/rtm.md) |

## 3. Estructura del repositorio

| Carpeta | Qué hay |
|---|---|
| `server/Celd.Api/` | API: `Controllers/`, `Domain/ReservationTransitions.cs`, `Auth/`, `Data/` (modelo, `Migrations/`, seed), `Errors/`, `Program.cs`, `Dockerfile` en `server/` |
| `tests/Celd.Api.Tests/` | `Unit/` (transiciones) e `Integration/` (HTTP + PostgreSQL real con Testcontainers, incluido PERF-01) |
| `client/` | SPA (Vite): `src/pages`, `src/components`, `src/api/apiClient.ts`; Vitest |
| `e2e/` | Playwright: E2E-01 (Reserve → Pickup → Return), E2E-02 (camino negativo), E2E-03 (cancelar), E2E-04 (estados de UI), E2E-05 (respuesta perdida), A11Y-01 (teclado + axe-core) |
| `scripts/` | `run-local.sh`/`.ps1` (todo en local), `perf-check.sh` (PERF-01 por HTTP) |
| `docs/` | SRS, ADRs, RTM, API, BD, operación, entregas por semana |
| `.github/workflows/ci.yml` | CI/CD |

## 4. Requisitos previos

| Herramienta | Versión | Para qué |
|---|---|---|
| .NET SDK | **8** (`global.json` la fija; un SDK 9 o 10 solo no sirve) | API y pruebas |
| Node.js | **20.19 o más nuevo** (`.nvmrc`) | SPA y E2E |
| PostgreSQL 16 **o** Docker | — | Base de datos local. Docker además es obligatorio para las pruebas del API (Testcontainers) |
| Git | cualquiera | — |

## 5. Configuración segura

**Nada de contraseñas ni cadenas de conexión en el repo** (SRS §2.3, NFR-SEC-002). `scripts/run-local.*` lo hace solo; a mano, con *user secrets* de .NET (quedan fuera del repo, en tu perfil):

```bash
cd server/Celd.Api
dotnet user-secrets set "ConnectionStrings:Celd" "Host=localhost;Port=5432;Database=celd;Username=celd;Password=<elige-una>"
dotnet user-secrets set "Seed:Student1Password" "<elige-una>"
dotnet user-secrets set "Seed:Student2Password" "<elige-una>"
dotnet user-secrets set "Seed:StaffPassword" "<elige-una>"
dotnet user-secrets list      # para consultarlas después
```

En un servidor son variables de entorno (`ConnectionStrings__Celd`, `Seed__…`). Plantilla con todas las variables por entorno, sin secretos: [`.env.example`](.env.example). Detalle en [`docs/operaciones.md`](docs/operaciones.md#2-configuración-variables-de-entorno).

## 6. Base de datos y seed

Al arrancar, el API **aplica las migraciones** de EF Core (ADR-003) y corre el **seed**: 8 items (CAM-01 … TRI-01) y los usuarios `student1`, `student2` (Student) y `staff1` (Staff) con las contraseñas de la configuración. Opcional: un tercer Student, `bruckman`, solo si existe `Seed:BruckmanPassword` (`docs/operaciones.md` §3). No duplica nada si ya existe. Si falta la contraseña de un usuario, ese usuario no se crea (se ve una advertencia en el log).

Crear la base de datos local a mano (si no usas `run-local`):

```bash
# Con PostgreSQL instalado (macOS: brew install postgresql@16 && brew services start postgresql@16)
psql -d postgres -c "CREATE ROLE celd LOGIN PASSWORD '<elige-una>';" && createdb -O celd celd
# o con Docker
docker run -d --name celd-db -e POSTGRES_USER=celd -e POSTGRES_PASSWORD=<elige-una> -e POSTGRES_DB=celd -p 5432:5432 postgres:16-alpine
```

## 7. Compilar y correr (a mano)

```bash
dotnet tool restore                                        # dotnet-ef con versión fija
dotnet build Celd.sln -c Release
dotnet run --project server/Celd.Api --launch-profile http # API en http://localhost:5080
```

En otra terminal:

```bash
cd client && npm ci && npm run dev                         # web en http://localhost:5173 (proxy /api → 5080)
```

Comprobar: `curl http://localhost:5080/api/health` → `{"status":"Healthy"}`; abrir http://localhost:5173 y entrar como `student1`.

Build de producción del SPA: `cd client && npm run build` (sale en `client/dist`). Imagen del API: `docker build --build-arg RELEASE_SHA=$(git rev-parse HEAD) -t celd-api server/`

## 8. Pruebas

| Qué | Comando | Necesita |
|---|---|---|
| API: unit + integración (incluye AC-04, AC-10 y PERF-01) | `dotnet test Celd.sln --logger "trx;LogFileName=server-tests.trx" --results-directory TestResults` | Docker corriendo |
| Solo concurrencia y atomicidad | `dotnet test Celd.sln --filter "FullyQualifiedName~ConcurrencyAndAtomicityTests"` | Docker |
| Solo unit tests | `dotnet test Celd.sln --filter "FullyQualifiedName~Unit"` | — |
| SPA | `cd client && npm ci && npm run typecheck && npm test && npm run build` | — |
| E2E (navegador) | `cd e2e && npm ci && npx playwright install chromium` y luego `CELD_STUDENT1_PASSWORD=… CELD_STUDENT2_PASSWORD=… CELD_STAFF_PASSWORD=… npx playwright test` | API + web corriendo sobre una BD **recién sembrada**; `CELD_BASE_URL` si la web no está en :5173 |
| Rendimiento por HTTP (AC-16) | `CELD_DB_URL=postgresql://celd:<pwd>@localhost:5432/celd CELD_STUDENT1_PASSWORD=… CELD_STAFF_PASSWORD=… scripts/perf-check.sh` | API corriendo, `psql`. **Solo en local:** agrega datos de prueba |

CI corre todo esto en cada PR y en cada push a `main` (sección 9). Guarda los resultados por SHA como artefactos (`server-test-results-<sha>`, `e2e-report-<sha>`) y pone los tiempos de PERF-01 en el resumen del run.

## 9. CI/CD

`.github/workflows/ci.yml`, en cada PR y push a `main`:

1. **API:** restore, build, gate de paquetes vulnerables, gate de migraciones faltantes, pruebas unit + integración con PostgreSQL real.
2. **SPA:** `npm audit` (altas/críticas fallan), typecheck, Vitest, build.
3. **E2E:** API + PostgreSQL + SPA reales (con CSP) y Playwright en Chromium; después PERF-01 por HTTP.
4. **Scripts `run-local`** en Linux (Docker y PostgreSQL instalado) y Windows.
5. **Imagen Docker** del API (en cada PR se construye; desde `main` se publica en GHCR con el SHA).
6. **Despliegue continuo** (solo `main`): despliega el SHA en Vercel, espera a que producción lo sirva, corre **DEP-01 automático** (E2E contra producción) y hace **rollback automático** si algo falla. Se activa cuando el dueño del repo configura las variables y secretos de `docs/operaciones.md` §3.
7. **Clon limpio** (workflow aparte, en cada push a `main`): una máquina nueva clona el repo, sigue este README y guarda un registro paso a paso con comandos, resultados, entorno y SHA (`scripts/verificar-clon-limpio.sh`).

Un check que falla pone el job en rojo y bloquea los pasos siguientes. Cómo demostrarlo (AC-14): [`docs/week5/03-pruebas-y-evidencia.md`](docs/week5/03-pruebas-y-evidencia.md#ac-14-demostración-de-un-check-que-falla).

## 10. Despliegue y recuperación

Producción: Vercel (`vercel.json`: service `frontend` estático + service `backend` en container) y Supabase PostgreSQL. Variables, cómo desplegar un commit, verificación post-despliegue (AC-15), rollback y respaldos: [`docs/operaciones.md`](docs/operaciones.md). La verificación automatizada en producción ya pasó (DEP-01 en [`docs/week5/03-pruebas-y-evidencia.md`](docs/week5/03-pruebas-y-evidencia.md)). **AC-15 en Pass:** Q-01 aprobado por el profesor (1 dic 2026), recorrido con testigo sobre `ba4e951` y DEP-01 automatizado sobre `fbcf4cc`, `de8b944` `7f44340` y el **release final `683e8b3`** (E2E 10/10 contra producción, CR-01/CR-02 y 429 en vivo). Evidencia en [`docs/week5/03-pruebas-y-evidencia.md`](docs/week5/03-pruebas-y-evidencia.md).

## 11. Problemas comunes

| Síntoma | Causa probable | Solución |
|---|---|---|
| `Falta la configuración ConnectionStrings:Celd` | No configuraste el user secret / la variable | Sección 5 |
| `A compatible .NET SDK was not found` | Solo tienes un SDK 9 o 10 | Instala el .NET SDK 8 (`global.json` lo fija) |
| La web no arranca: Vite pide otra versión de Node | Node < 20.19 | Actualiza Node (`.nvmrc`) |
| No se puede iniciar sesión | Faltaban las contraseñas `Seed:*` cuando se creó la BD | Configúralas y vuelve a arrancar: el seed crea los usuarios que falten. Si cambiaste una contraseña de un usuario que ya existe, borra la BD local (`run-local --reset`) |
| Las pruebas del API fallan con `Docker is either not running` | Docker apagado | Inicia Docker Desktop o el servicio |
| `403` con "token CSRF" | No se pidió `/api/auth/csrf` o no se renovó tras el login | La SPA lo hace sola; en scripts, pedirlo y mandarlo en `X-CSRF-TOKEN` |
| `413` al llamar al API | Body de más de 64 KB | Es intencional (hardening) |
| E2E falla en "Available" o encuentra varias filas | La BD local ya tiene reservas de corridas anteriores | Corre E2E sobre una BD nueva (`run-local --reset`) |

## 12. Limitaciones conocidas

- **Vercel Container runtime y Services están en Beta;** plan Hobby: una región (`iad1`), arranque en frío después de 5 min sin tráfico.
- **Accesibilidad:** A11Y-01 (teclado + axe-core) corre en CI, pero no reemplaza una prueba con lector de pantalla por una persona.
- **AC-13 en Pass** (DOC-01 de Fernando desde un clon limpio de `ab5facb`, H6-08); falta el registro paso a paso con capturas. Del recorrido con testigo de AC-15 tampoco hay capturas.
- **Límite de intentos:** el contador está en PostgreSQL y lo comparten todas las instancias (ADR-006). Detrás de un NAT, un atacante y una persona legítima comparten IP y la persona puede recibir 429 durante como máximo una ventana (60 s).
- **CR-01 y CR-02 aprobados (SRS v1.2):** cupo de 3 reservas activas por Student, vencimiento a las 48 h sin recoger y devolución a los 7 días ([cambios al SRS](docs/srs/CELD-SRS-v1.2-cambios.md), [ADR-007](docs/adr/ADR-007-cr-02-vencimiento-y-devolucion.md)). El vencimiento se aplica cuando alguien consulta (no hay proceso en segundo plano), y una reserva creada antes de encenderlo no vence.
- **Respaldo de producción:** el ensayo completo está automatizado en `scripts/ensayo-respaldo-produccion.sh`; necesita la URI de Supabase del dueño del proyecto (`docs/operaciones.md` §6).
- **Branch protection y secretos del despliegue continuo:** los configura el dueño del repo (`docs/operaciones.md` §3 y §8); hasta entonces, PR, CI y despliegue dependen de la disciplina del equipo.
- **Falta confirmar la rotación de la contraseña de la BD** en Supabase (H5-11).
- `ReservationMapping` está pendiente de aprobación del equipo como helper (H-07).

## 13. Historial de entregas

| Semana | Documentos |
|---|---|
| Week 1 | [`docs/week1/`](docs/week1/): registro y profile, arquitectura, preguntas del SRS, hallazgos, plan, guía de defensa, deck del Day 2 |
| Week 2 | [`docs/week2/`](docs/week2/): implementación y pruebas, hallazgos |
| Day 5 | [`docs/week5/`](docs/week5/): hallazgos, arquitectura y evolución, hardening, pruebas y evidencia |
| Day 6 | [`docs/week6/`](docs/week6/): Review Findings Log del Day 6 y presentación |
| Day 7 | [`docs/week7/`](docs/week7/): auditoría final de AC, arquitectura original contra final y mantenimiento, registro de IA, hallazgos del Day 7 y presentación final · [`docs/release-notes.md`](docs/release-notes.md) |

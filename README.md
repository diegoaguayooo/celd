# CELD: Campus Equipment Lending Desk (Grupo 1)

Proyecto de COMP 3402, Software Engineering II. Sistema web para que estudiantes reserven equipo del campus y el personal del lending desk registre pickup y return.

**Estado:** Week 2 en `main` (PR #1, #2 y #3 merged). CI en verde: 76/76 pruebas del API, 6/6 Vitest y E2E 2/2. Ver `docs/week2/01-implementacion.md` y `docs/rtm.md`.

## Equipo
| Miembro | Rol |
|---|---|
| Diego Aguayo | Project Manager |
| Fernando Colombo | Frontend + QA Lead |
| Luis Cátala | Backend Lead |

## Documentos
| Documento | Ruta |
|---|---|
| SRS (referencia) | `docs/srs/CELD-SRS-v1.1.1.md` |
| Student Guide Week 1 | `docs/srs/Week-01-Student-Guide-v1.2.0.md` |
| Registro de grupo y profile | `docs/week1/00-registro-grupo-perfil.md` |
| Arquitectura propuesta | `docs/week1/01-arquitectura.md` |
| ADR-001 | `docs/adr/ADR-001-arquitectura-inicial-perfil-a.md` |
| ADR-002 | `docs/adr/ADR-002-despliegue-vercel-supabase.md` |
| Presentación Day 2 | `docs/week1/CELD-Grupo1-Day2.pptx` |
| Preguntas sobre el SRS | `docs/week1/02-preguntas-srs.md` |
| Hallazgos de la revisión (Week 1) | `docs/week1/03-hallazgos-revision.md` |
| Plan de trabajo | `docs/week1/04-plan-de-trabajo.md` |
| Guía de defensa | `docs/week1/05-guia-defensa.md` |
| RTM | `docs/rtm.md` |
| Implementación y pruebas (Week 2) | `docs/week2/01-implementacion.md` |
| Hallazgos de la revisión (Week 2) | `docs/week2/02-hallazgos-revision.md` |

## Stack
React + TypeScript · ASP.NET Core Web API · EF Core · PostgreSQL (Supabase) · Cookie auth · GitHub Actions · Vercel

## Verlo funcionando en tu laptop

Un solo comando levanta la base de datos, el API y la web: **Windows** doble clic en `correr-celd.cmd`; **macOS/Linux** `scripts/run-local.sh`. Guía completa y guion de prueba: [`docs/correr-local.md`](docs/correr-local.md).

## Estructura

| Carpeta | Qué hay |
|---|---|
| `server/Celd.Api/` | API ASP.NET Core 8 (Profile A: lógica en los controllers) |
| `tests/Celd.Api.Tests/` | Pruebas unit + integración (PostgreSQL real con Testcontainers) |
| `client/` | SPA React + TypeScript (Vite) |
| `e2e/` | Pruebas end-to-end con Playwright |

## Requisitos previos

- .NET SDK 8 (`dotnet --list-sdks`)
- Docker en marcha (para PostgreSQL local y para Testcontainers)
- Node.js 20

## Configuración segura

Nada de contraseñas ni cadenas de conexión en el repo (SRS §2.3, NFR-SEC-002). En desarrollo se usan *user secrets*:

```bash
cd server/Celd.Api
dotnet user-secrets set "ConnectionStrings:Celd" "Host=localhost;Port=5432;Database=celd;Username=postgres;Password=<elige-una>"
dotnet user-secrets set "Seed:Student1Password" "<elige-una>"
dotnet user-secrets set "Seed:Student2Password" "<elige-una>"
dotnet user-secrets set "Seed:StaffPassword" "<elige-una>"
```

En un servidor se usan variables de entorno: `ConnectionStrings__Celd`, `Seed__Student1Password`, `Seed__Student2Password`, `Seed__StaffPassword`.

Usuarios del seed: `student1`, `student2` (Students) y `staff1` (Staff). Items: 8 equipos con asset codes únicos.

## Correr en local

```bash
# 1) PostgreSQL local (misma contraseña que pusiste en la cadena de conexión)
docker run -d --name celd-db -e POSTGRES_PASSWORD=<elige-una> -e POSTGRES_DB=celd -p 5432:5432 postgres:16-alpine

# 2) API en http://localhost:5080 (crea el schema "celd" y el seed al arrancar)
dotnet run --project server/Celd.Api --launch-profile http

# 3) SPA en http://localhost:5173 (el proxy de Vite manda /api al API)
cd client && npm ci && npm run dev
```

## Pruebas

```bash
# API: unit + integración (necesita Docker; Testcontainers levanta PostgreSQL solo)
dotnet test Celd.sln --logger "trx;LogFileName=server-tests.trx" --results-directory TestResults

# SPA
cd client && npm ci && npm run typecheck && npm test

# End-to-end (con API + SPA corriendo sobre una BD recién sembrada)
cd e2e && npm ci && npx playwright install chromium
CELD_STUDENT1_PASSWORD=... CELD_STUDENT2_PASSWORD=... CELD_STAFF_PASSWORD=... npx playwright test
```

CI (GitHub Actions) corre lo mismo en cada PR: `.github/workflows/ci.yml`. Los resultados del API quedan como artefacto `server-test-results-<SHA>`.

## Problemas comunes

| Síntoma | Causa probable | Solución |
|---|---|---|
| `Falta la configuración ConnectionStrings:Celd` | No configuraste el user secret | Ver "Configuración segura" |
| No se puede iniciar sesión | Faltan las contraseñas `Seed:*` cuando se creó la BD | Configúralas, borra la BD (`docker rm -f celd-db`) y vuelve a arrancar |
| Las pruebas fallan con `Docker is either not running` | Docker apagado | Iniciar Docker Desktop / el servicio |
| `403` con "token CSRF" | El cliente no pidió `/api/auth/csrf` o no lo renovó después del login | La SPA lo hace sola; en scripts, pedirlo y mandarlo en `X-CSRF-TOKEN` |
| E2E falla en "Available" | La BD ya tiene ese item prestado de un run anterior | Correr E2E sobre una BD nueva |

## Limitaciones conocidas

Ver `docs/week2/01-implementacion.md` §4 (sin migraciones de EF Core todavía, PERF-01 sin script, pruebas manuales MAN-* sin ejecutar). Despliegue (Vercel + Supabase, ADR-002) pendiente de aprobación (Q-01).

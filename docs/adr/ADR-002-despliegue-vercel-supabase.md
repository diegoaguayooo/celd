# ADR-002: Despliegue en Vercel con base de datos en Supabase

| Campo | Valor |
|---|---|
| Estado | **Aceptado**: el profesor aprobó Q-01 el 1 dic 2026 (antes: Propuesto, ver historial) |
| Fecha | 3 nov 2026 |
| Decisores | Diego Aguayo, Fernando Colombo, Luis Cátala |
| Requisitos afectados | NFR-DEP-001, NFR-SEC-001, NFR-SEC-002, NFR-REL-001, NFR-REL-002, DR-005 |

## Contexto

El SRS §2.2 pide Azure o un equivalente aprobado. El equipo prefiere Vercel por simplicidad y quiere una base de datos que se integre con Claude. El stack obligatorio (ASP.NET Core + EF Core + base de datos relacional + cookie auth) no cambia.

## Decisión

1. **Un solo proyecto de Vercel con dos services:** `frontend` (build estático de React) y `backend` (ASP.NET Core en el Container runtime, desde un `Dockerfile`). `vercel.json` usa `rewrites` para mandar `/api/*` al backend y lo demás al frontend.
2. **Supabase solo como PostgreSQL**, conectado con Npgsql por el session pooler. Tablas en el schema `celd`.
3. **No se usa Supabase Auth**: la autenticación es la cookie de ASP.NET Core (SRS §2.2, §1.2).
4. **Conectores de Claude** (Supabase MCP, Vercel MCP) solo contra un entorno de desarrollo.

## Alternativas consideradas

| Opción | Por qué no |
|---|---|
| Firebase (Firestore) | NoSQL. Viola "EF Core con base de datos relacional" y no tiene índice único parcial, que es la garantía de BR-RES-002. |
| Vercel solo para frontend + API en Render/Azure | Funciona, pero son dos plataformas y dos dominios. Queda como **plan B**. |
| Todo en Azure | Es lo que pide el SRS por defecto; más configuración para el equipo. Plan B si el profesor no aprueba. |

## Consecuencias

**Positivas:** un solo dominio (cookies first-party, CSRF simple); una sola plataforma; integración con Claude por conectores oficiales.

**Negativas / riesgos:** el Container runtime de Vercel está en Beta; cold start de .NET después de 5 min sin tráfico; Supabase expone `public` por su API REST (mitigado con schema `celd`); requiere aprobación del profesor.

## Historial de revisiones

| Fecha | Cambio | Motivo |
|---|---|---|
| 2026-11-03 | Versión original propuesta | |
| 2026-11-30 | **Desplegado** en Vercel (`celd-grupo1`, equipo FlowTech, plan Hobby, región `iad1`) con Supabase (`celd-grupo1`, `us-east-1`, plan gratis). Ajustes que salieron del despliegue real: (a) el contexto de build del container es el *root* del service, así que el `Dockerfile` se volvió autocontenido en `server/`; (b) las llaves de Data Protection van en la BD (varias instancias, H5-09); (c) las peticiones usan el *transaction pooler* (6543) y el arranque el *session pooler* (5432) sin pool (H5-10). **Excepción a la regla 9 de CLAUDE.md, aprobada por Luis:** el proyecto de Supabase se creó con el MCP; el esquema y los datos los creó el API (migraciones y seed) y nada hecho por MCP se usa como evidencia. **Q-01 (aprobación del profesor) sigue pendiente**: si no se aprueba, se mueve el mismo contenedor al plan B. | Day 5: despliegue |
| 2026-11-30 | Sin cambio de decisión. Preparado para cualquier destino: imagen Docker sin root con el SHA (`/api/version`), `/api/health`, migraciones (ADR-003), job `deploy` detrás del environment `production` y procedimiento de rollback en `docs/operaciones.md`. **Sigue pendiente Q-01**; AC-15 no se reporta hasta desplegar y verificar. | Day 5: producción y CI/CD |
| 2026-12-01 | **Aceptado.** El profesor aprobó Vercel + Supabase como equivalente (Q-01). AC-15 verificado con testigo (Jeffrey) sobre `ba4e951`. El plan B (Render o Azure con el mismo `Dockerfile`) queda solo como contingencia. | Day 6: aprobación del destino |

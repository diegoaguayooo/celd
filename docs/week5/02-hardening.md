# Production hardening (Day 5)

**Grupo 1** · Profile A · Rama `week5/day5-hardening` · Guía: COMP 3402 Day 5 v2.2.2, sección *Production hardening*.

> Regla: cada cambio dice **qué**, **por qué** y **cómo se verificó**. "Verificado en local" es lo que se corrió en la laptop de Luis el 30 nov 2026 (macOS arm64, .NET SDK 8.0.427, Node 24, PostgreSQL 16.15); la evidencia por SHA de CI se enlaza en `docs/rtm.md` cuando el run termina. Lo marcado **Obligatorio** sale del SRS; lo marcado **Recomendado** es una medida adicional que el equipo eligió por su relación beneficio/riesgo.

## 1. Cambios hechos

| Área | Cambio | Obligatorio / Recomendado | Por qué | Cómo se verificó |
|---|---|---|---|---|
| Seguridad | Cabeceras en **todas** las respuestas del API, también errores: `nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, `CSP: default-src 'none'; frame-ancestors 'none'`, `Cache-Control: no-store` (`Program.cs`) | Recomendado | El API solo devuelve JSON: nada debe incrustarse, adivinarse ni cachearse (los datos de reservas son privados y el estado del servidor manda, BR-RES-007) | IT-SEC-02; `curl -i` en local sobre 200 y 404 |
| Seguridad | HSTS en producción; `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` en la imagen (la plataforma termina HTTPS) | Obligatorio (NFR-SEC-002: cookie segura en el despliegue) | La cookie ya era `Secure` en producción; con los forwarded headers el API sabe que la petición fue HTTPS y manda HSTS | Revisión de código; se verifica en DEP-01 paso 8 (pendiente de despliegue) |
| Seguridad | CSP estricta y cabeceras del SPA (`client/vite.config.ts` → `securityHeaders`), aplicadas por `vite preview` | Recomendado | Mitiga XSS e inyección de recursos. `vite preview` es lo que corre E2E en CI: si la CSP rompe la app, E2E falla antes del despliegue | E2E-01/02/03 pasaron en local contra `vite preview` con la CSP; `curl -I` muestra la cabecera |
| Seguridad | Body máximo 64 KB; un body más grande es **413 `validation`**, no 500 | Recomendado | Antes Kestrel aceptaba 30 MB y el error salía como 500 (`server-error`), que es engañoso. Login y reservar mandan < 1 KB | IT-SEC-03; `curl` en local: 413 con ProblemDetails |
| Seguridad | Build del SPA sin *source maps* | Recomendado | No publicar el código fuente con comentarios | `npm run build` no genera `.map` |
| Configuración | En producción el API **no arranca** sin `ConnectionStrings__Celd` (*fail fast*) | Recomendado | Antes arrancaba "sano" y fallaba en la primera petición | Revisión de código |
| Configuración | `appsettings.Production.json`: logs en JSON, EF Core en `Warning` | Recomendado | Logs que la plataforma puede filtrar; sin SQL con parámetros en producción | Revisión de código |
| Configuración | Variables y secretos documentados en `docs/operaciones.md` §2; nada en el repo ni en la imagen | Obligatorio (NFR-SEC-002, SRS §2.3) | — | `git grep` sin contraseñas; `.dockerignore` deja fuera `.env*` y `.local/` |
| Manejo de errores | Excepciones de Kestrel por petición mal formada (`BadHttpRequestException`) → su 4xx con `type: validation` | Obligatorio (FR-ERR-001: distinguir categorías) | Era un 500 para un error del cliente | IT-SEC-03 |
| Integridad de datos | **Migraciones de EF Core** (ADR-003) con *baseline* de BD viejas; CI falla si falta una migración | Obligatorio (DR-005, NFR-DEP-001) | H-06: el esquema no se podía cambiar después de desplegar | IT-DATA-03; en local: BD con 13 reservas adoptada sin pérdida, BD vacía migrada con el índice parcial |
| Integridad de datos | Sin cambios en la garantía de concurrencia ni en la atomicidad (índice parcial, `xmin`, un `SaveChanges`) | Obligatorio | Se refactorizó cómo se arma el History Event (H-03) sin tocar la transacción | UT-LIFE-02 + IT-RES-03/03b/08/08b/09/10 en CI |
| Observabilidad | `GET /api/health` (API + BD, 200/503) y `GET /api/version` (SHA del release) | Recomendado (version: apoya AC-15) | Health check de la plataforma, monitor de uptime y saber qué commit está desplegado | IT-OPS-01; `curl` en local |
| Rendimiento | PERF-01 in-process en CI y `scripts/perf-check.sh` por HTTP real | Obligatorio (NFR-PERF-001, AC-16) | Faltaba el script (S-09) | Local: máx. 7.2 ms con 50 items / 100 reservas históricas (ver `03-pruebas-y-evidencia.md`) |
| Dependencias | NuGet al último parche de 8.0: `System.Text.Json` 8.0.6, `Microsoft.Extensions.Caching.Memory` 8.0.1, Npgsql EF 8.0.11, EF Design / HealthChecks / Mvc.Testing 8.0.34, Testcontainers 4.17 | Recomendado | `dotnet list package --vulnerable` reportaba 4 avisos **High** (2 en el API, 2 solo en pruebas vía SSH.NET) | `dotnet list package --vulnerable --include-transitive`: sin vulnerabilidades; gate en CI |
| Dependencias | npm: `react-router-dom` 7, `vite` 8, `vitest` 5, `@vitejs/plugin-react` 6, `@playwright/test` 1.65 | Recomendado | `npm audit`: 8 avisos en el SPA (2 críticos, 1 alto; solo `react-router` llega al bundle) y 2 altos en E2E | `npm audit`: 0 en ambos; gate `--audit-level=high` en CI. Typecheck, 16 Vitest, build y E2E 3/3 en local |
| Dependencias | SDK de .NET fijado a 8 (`global.json` `rollForward: latestFeature`), `dotnet-ef` fijado en `.config/dotnet-tools.json`, Node ≥ 20.19 (`engines`, `.nvmrc`); los scripts `run-local` revisan esas versiones | Obligatorio (NFR-CI-001: toolchain reproducible) | Con `latestMajor` un SDK 10 podía compilar en vez del 8 | `dotnet build` en local; los scripts rechazan Node 20.18 |
| Build de producción | Imagen Docker: usuario **sin root**, `ASPNETCORE_ENVIRONMENT=Production`, SHA adentro, `.dockerignore` | Recomendado | Menos impacto si el proceso se compromete; trazabilidad del release | Job `image` de CI comprueba `id -u ≠ 0` y el SHA dentro de la imagen |
| CI/CD | Token de GitHub de solo lectura, cancelación de corridas viejas, imagen publicada solo desde `main` con el SHA, despliegue detrás del environment `production` + smoke test del SHA | Obligatorio (NFR-CI-001) / Recomendado | Entrega controlada de releases verificados | Ver `03-pruebas-y-evidencia.md` (CI-01, CI-02) |
| Seguridad / Fiabilidad | Llaves de Data Protection en la BD, compartidas por todas las instancias (H5-09) | Obligatorio en producción (FR-AUT-001: la sesión debe seguir valiendo) | En Vercel cada instancia tenía sus llaves y la cookie daba 401 en otra instancia | IT-SEC-04; 4 procesos locales; 80/80 peticiones autenticadas en paralelo en producción |
| Integridad / Disponibilidad | Arranque con `pg_advisory_lock` (migra, siembra y crea la llave una sola vez); conexión de arranque sin pool y con reintentos; peticiones por el transaction pooler de Supabase (H5-10) | Obligatorio en producción | El session pooler (15 clientes) se agotaba con varias instancias | IT-DATA-04, UT-CFG-01; arranque en frío 20/20 y redeploy forzado OK en producción |
| Recuperación | Rollback, respaldo y restauración en `docs/operaciones.md` §5–6 | Obligatorio (NFR-DEP-001: rollback/recovery documentado) | — | Procedimiento escrito; **la restauración no se ha ensayado todavía** |

## 2. Investigado y NO hecho (con razón)

| Medida | Decisión | Razón |
|---|---|---|
| CORS | **No se configura** | El navegador habla con un solo origen (proxy/rewrites). Sin política CORS, el navegador bloquea llamadas desde otros sitios, que es lo que queremos. |
| Limitar intentos de login (*rate limiting*) | **Hecho (4 dic 2026, ADR-004)** | Login 20/min por IP y crear reservas 30/min por usuario; 429 con `type: rate-limited` (nuevo tipo decidido en ADR-004) y `Retry-After`. También: login sin diferencia de tiempos, vida máxima de sesión de 8 h. Ver `docs/week6/04-revision-vacios.md`. |
| `UseHttpsRedirection` en el API | No | La plataforma termina HTTPS y redirige; el contenedor solo escucha HTTP interno. |
| Fijar las *actions* de GitHub por SHA | No por ahora | Más seguro contra un tag movido, pero difícil de mantener sin Dependabot. Se usan las versiones mayores oficiales (`@v4`). |
| Varias instancias del API | **Ya soportado** | Vercel escala solo; H5-09 y H5-10 lo resolvieron. |
| Rotar contraseñas demo sin tocar la BD | No | El seed solo crea usuarios que faltan. Cambiar una contraseña hoy requiere actualizar el hash en la BD; queda como limitación conocida. |
| Dependabot / *branch protection* / revisores del environment | Recomendado, **lo configura un admin del repo** | Son ajustes del repositorio, no del código (`docs/operaciones.md` §8). |

## 3. Hallazgos que salieron del hardening

Ver `docs/week5/00-hallazgos.md` (H5-01 a H5-06): vulnerabilidades, el 413 que salía como 500, la regresión de React Router 7 que detectó E2E-01 y las filas del filtro anterior en la cola de Staff.

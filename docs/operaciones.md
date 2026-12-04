# Operación de CELD: configuración, despliegue, verificación y recuperación

**Grupo 1** · NFR-DEP-001, NFR-SEC-002, NFR-REL-002, AC-15 · Decisión de destino: ADR-002 (Vercel + Supabase, **aprobado por el profesor (Q-01, 1 dic 2026)**; plan B de contingencia: el mismo contenedor en Render o Azure).

> **Despliegue actual (30 nov 2026):** https://celd-grupo1.vercel.app · Vercel `celd-grupo1` (equipo FlowTech, Hobby, `iad1`) · Supabase `celd-grupo1` (ref `qqfozgurzevpvjhyjann`, `us-east-1`). El commit que corre lo dice `GET /api/version`. Evidencia: `docs/week5/03-pruebas-y-evidencia.md` (DEP-01).
>
> Este documento dice **cómo** se despliega y se recupera. Que un despliegue se hizo y pasó se demuestra solo con evidencia registrada en `docs/rtm.md` (URL, SHA, fecha, quién lo vio). Nada de este archivo es evidencia por sí mismo.

## 1. Piezas del release

| Pieza | Qué es | De dónde sale |
|---|---|---|
| API | Imagen Docker `ghcr.io/diegoaguayooo/celd/celd-api:<sha>` (ASP.NET Core 8, usuario sin privilegios, puerto 8080) | Job `image` de CI, solo desde `main` después de que pasan todos los checks |
| SPA | Carpeta `client/dist` (`npm ci && npm run build`) | Build estático; cualquier hosting estático |
| Base de datos | PostgreSQL 16 (Supabase según ADR-002), schema `celd` | Migraciones de EF Core al arrancar el API (ADR-003) |

El navegador debe ver **un solo origen**: el hosting del SPA reenvía `/api/*` al API (rewrite/proxy). Así la cookie es *first-party* y no hace falta CORS.

## 2. Configuración (variables de entorno)

Ningún valor secreto va en el repo, en la imagen ni en los logs (NFR-SEC-002). Se cargan como **secretos de la plataforma**.

| Variable | Obligatoria | Ejemplo / valor | Notas |
|---|---|---|---|
| `ConnectionStrings__Celd` | **Sí** (sin ella el API no arranca en producción) | `Host=…;Port=5432;Database=postgres;Username=…;Password=…;SSL Mode=Require` | En Supabase: *session pooler* o conexión directa, **no** el transaction pooler (6543) para migraciones. |
| `Seed__Student1Password`, `Seed__Student2Password`, `Seed__StaffPassword` | Primer arranque, o para cambiarlas con `Seed__ResetPasswords` | 4 palabras + 2 dígitos, p. ej. `pino-cacao-faro-trigo-47`, al azar (≈ 42.6 bits, H6-09) | Crean los usuarios demo si no existen. Se entregan al profesor por un canal privado, nunca en el repo ni en las slides. |
| `Seed__BruckmanPassword` | No | 5 palabras de `scripts/palabras-programacion.txt` + 2 dígitos, al azar (≈ 46.6 bits) | Crea el Student opcional `bruckman` (cuenta para el profesor). Sin la variable no se crea; con `Seed__ResetPasswords` también se puede cambiar. Ver §3 "Crear el usuario bruckman en producción". |
| `RateLimiting__LoginPerMinute`, `RateLimiting__ReservationsPerMinute` | No | `20`, `30` (por defecto) | ADR-004: intentos por minuto por IP (login) y por usuario (crear reservas); al pasarse, 429 `rate-limited`. Límite por instancia. |
| `Auth__AbsoluteSessionMinutes` | No | `480` (por defecto) | ADR-004: vida máxima de una sesión aunque la cookie se renueve. |
| `Reservations__MaxActivePerStudent` | No | `0` (por defecto = sin límite) | CR-01 propuesto. **No activar sin aprobación del profesor**: cambia UC-002 y AC-03. |
| `ASPNETCORE_ENVIRONMENT` | Ya viene en la imagen | `Production` | Activa cookie `Secure`, HSTS, logs JSON y el *fail fast* de configuración. |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | Ya viene en la imagen | `true` | La plataforma termina HTTPS; con esto el API sabe que la petición original fue HTTPS. Solo es seguro si el contenedor **no** se expone directo a internet. |
| `Release__Sha` | Ya viene en la imagen | SHA del commit | Lo muestra `GET /api/version` (AC-15). |
| `AllowedHosts` | Recomendado | `celd-grupo1.vercel.app` | Rechaza peticiones con otro `Host`. |
| `Database__MigrateOnStartup` | No | `true` (por defecto) | `false` si se aplican migraciones como paso aparte. Con varias instancias ya no hace falta: el arranque usa un candado (ADR-003). |
| `Database__RuntimePort` | **Sí en Supabase** | `6543` | Las peticiones usan el *transaction pooler* (mismo host y usuario que `ConnectionStrings__Celd`); el arranque sigue en el *session pooler* (5432). Sin esto, varias instancias agotan los 15 clientes del session pooler (H5-10). |
| `Database__MaxPoolSize` | No | `10` (por defecto) | Conexiones por instancia hacia el transaction pooler. |
| `PORT` | **Sí en Vercel** | `8080` | Puerto al que Vercel manda el tráfico del container (la imagen escucha en 8080). |

Para CI/CD (Settings → Secrets and variables → Actions):

| Nombre | Tipo | Uso |
|---|---|---|
| `CELD_PROD_URL` | Variable | URL pública. Si no existe, el job `deploy` no corre. |
| `VERCEL_TOKEN` | Secreto | Token de Vercel (Account Settings → Tokens) con acceso al equipo FlowTech. |
| `VERCEL_ORG_ID`, `VERCEL_PROJECT_ID` | Variables | `team_flsXafFieaX2EZPk0zocAcKM` y `prj_JA9VhgmfrHdITU8NARrumE2Kync9` (de `.vercel/project.json`; no son secretos). |

## 3. Desplegar

### Primera vez

1. Crear la base de datos (Supabase u otro PostgreSQL 16) y guardar su cadena de conexión como secreto.
2. Desplegar el API con la imagen `celd-api:<sha>` (o con `docker build server/`, pasando `--build-arg RELEASE_SHA=<sha>`) y las variables de §2. Al arrancar aplica `InitialCreate` y crea el seed.
3. Desplegar el SPA (`client/dist`) con:
   - *rewrite* de `/api/*` → URL interna del API, y de todo lo demás → `/index.html` (rutas del SPA);
   - las cabeceras de seguridad de `client/vite.config.ts` (`securityHeaders`: CSP, `X-Frame-Options`, etc.).
4. Configurar en GitHub la variable `CELD_PROD_URL`, `VERCEL_ORG_ID`, `VERCEL_PROJECT_ID`, el secreto `VERCEL_TOKEN` y, en *Environments → production*, **revisores obligatorios** (así nadie despliega sin aprobación).
5. Hacer la verificación de §4 y registrarla.

### Cada release

`main` es lo único que se despliega. El flujo es: PR → CI verde → merge → CI en `main` publica la imagen con el SHA → job `deploy` (si está configurado y aprobado) despliega ese SHA con la CLI de Vercel → espera a que `GET /api/version` devuelva ese SHA → smoke test (`/api/health`, catálogo, SPA).

### En Vercel + Supabase (lo que está hecho)

| Paso | Comando / lugar |
|---|---|
| Configuración del proyecto | `vercel.json` (services `frontend` y `backend`, rewrite `/api/*`) y `.vercelignore` (nada de `.local/` ni `.env*` se sube) |
| Variables | `PORT=8080`, `Database__RuntimePort=6543`, `Seed__…` (producción), `ConnectionStrings__Celd` con `scripts/vercel-set-connection.sh` (pide la URI del *Session pooler* y la contraseña sin mostrarlas; solo producción) |
| Desplegar un commit | `npx vercel deploy --prod --env Release__Sha=$(git rev-parse HEAD)` desde un árbol limpio en ese commit |
| Ver qué corre | `curl https://celd-grupo1.vercel.app/api/version` |
| Logs | `npx vercel logs --environment production --since 15m` |
| Rollback rápido | `npx vercel rollback` (vuelve al despliegue de producción anterior) o *Promote* de un despliegue anterior en el panel |
| Contraseñas demo | Generadas al azar (4 palabras + 2 dígitos, p. ej. `pino-cacao-faro-trigo-47`); copia privada en `.local/produccion-credenciales.txt` (fuera de git, permisos 600). Se entregan al profesor por un canal privado. |

En CI, el job `deploy` hace lo mismo con `VERCEL_TOKEN` (secreto) cuando existe la variable `CELD_PROD_URL`.

### Cambiar las contraseñas demo de producción

El seed solo crea usuarios que faltan. Para cambiar la contraseña de uno que ya existe, sin tocar la BD a mano:

1. En Vercel (solo producción), poner los valores nuevos en `Seed__Student1Password`, `Seed__Student2Password` y `Seed__StaffPassword`, y `Seed__ResetPasswords=true`.
2. Redesplegar. Al arrancar, dentro del candado de migraciones, el seed cambia el hash de cada usuario cuya contraseña es distinta y **rota su `SecurityStamp`** (sus sesiones abiertas dan 401). A quien ya tenía esa contraseña no le hace nada (IT-SEC-05).
3. Probar el login con las nuevas y quitar `Seed__ResetPasswords` (o dejarlo: sin cambios de contraseña no hace nada).
4. Guardar las nuevas en `.local/produccion-credenciales.txt` y avisar al equipo por el canal privado.

### Crear el usuario `bruckman` en producción

`bruckman` es un tercer Student opcional (el SRS pide al menos dos). Lo crea el seed al arrancar, igual que a los demás:

1. Generar la contraseña con el formato de las demo (4 palabras de `scripts/palabras-demo.txt` + 2 dígitos, al azar) y guardarla solo en `.local/produccion-credenciales.txt` (fuera de git).
2. En Vercel (solo producción): `printf %s "$valor" | npx vercel env add Seed__BruckmanPassword production` (si ya existe: `vercel env update … --yes`). Nunca imprimir el valor.
3. Desplegar un commit que ya incluya el cambio del seed (PR "usuario bruckman") y verificar con DEP-01. **Esto cambia el SHA de producción**: hacerlo después de la presentación del Day 6 o actualizar las slides.
4. Comprobar: login de `bruckman` → 200, `/api/auth/me` → `role: Student`, `/api/staff/reservations` → 403.

## 4. Verificar un despliegue (DEP-01, AC-15)

Hacerlo con alguien que mire (testigo) y guardar capturas. Registrar en `docs/rtm.md`: URL, SHA, fecha/hora, quién lo hizo y quién lo vio.

| # | Paso | Resultado esperado |
|---|---|---|
| 1 | `GET <url>/api/version` | `sha` = el commit que se quiso desplegar |
| 2 | `GET <url>/api/health` | `{"status":"Healthy"}` |
| 3 | Abrir `<url>` en una ventana privada | Catálogo con los 8 items, sin errores en la consola (CSP) |
| 4 | Login como `student1`, reservar un item Available | Aviso "Reservaste…"; el item queda *Tu reserva* / Unavailable |
| 5 | Logout; login como `staff1` → Cola de Staff → Registrar pickup | La reserva pasa a CheckedOut con su evento en el historial |
| 6 | Registrar return | Returned; historial Created → PickedUp → Returned con actor y hora |
| 7 | Reiniciar el API desde la plataforma y volver a abrir la reserva | Sigue Returned con el mismo historial (persistencia, NFR-REL-002) |
| 8 | Revisar cabeceras: `curl -sI <url>/api/equipment` | `Strict-Transport-Security`, `X-Content-Type-Options`, `Cache-Control: no-store`; la cookie `celd.auth` con `Secure` |

## 5. Rollback (release que falla)

El objetivo es volver a servir **el último SHA que pasó la verificación**.

1. **Detener el daño:** si el job `deploy` falla en "Esperar SHA" o en el smoke test, el release no está verificado. Avisar al equipo y no dar la URL por buena.
2. **Volver al release anterior:**
   - Plataforma con historial de despliegues (Vercel, Render, Azure): *Redeploy / Promote* del despliegue anterior.
   - Desde la imagen: desplegar `celd-api:<sha-anterior>` (las imágenes por SHA nunca se sobrescriben).
   - Desde git: `git revert <commit-malo>` en un PR → CI verde → merge; el pipeline despliega el revert. **Nunca** `push --force` a `main`.
3. **Base de datos:** las migraciones son hacia adelante (ADR-003). Si el release malo solo cambió código, el rollback de código basta. Si aplicó una migración incompatible con el código anterior, restaurar el respaldo tomado antes del release (§6) y luego desplegar el SHA anterior.
4. **Confirmar:** `GET /api/version` muestra el SHA anterior y se repite §4 (pasos 1–6).
5. **Registrar** el incidente en los hallazgos de la semana: qué falló, cómo se detectó, qué se hizo y la prueba que lo evitará.

## 6. Respaldo y restauración

| Qué | Cómo |
|---|---|
| Antes de cada release con migración | `pg_dump --format=custom --schema=celd "$CELD_DB_URL" -f celd-<fecha>-<sha>.dump` y guardarlo fuera del repo (contiene hashes de contraseñas y datos de reservas). |
| Supabase | Revisar en el panel (*Database → Backups*) qué respaldos automáticos incluye el plan contratado; no asumir PITR si el plan no lo tiene. |
| Restaurar en una BD nueva (lo más seguro) | `pg_restore --no-owner --dbname "$NUEVA_DB_URL" celd-<fecha>-<sha>.dump`, apuntar `ConnectionStrings__Celd` a la nueva BD y reiniciar el API. |
| Restaurar encima de la actual | `pg_restore --clean --if-exists --no-owner --schema=celd --dbname "$CELD_DB_URL" …` con el API detenido. |
| Probar la restauración | **Ensayado en local el 1 dic 2026**: dump de 36 KB, restauración en una BD nueva, API Healthy sobre la copia, mismos conteos y la misma sesión sirve (detalle en `docs/week5/03-pruebas-y-evidencia.md`). Falta repetirlo con un respaldo de producción. |

## 7. Observabilidad

| Señal | Dónde |
|---|---|
| ¿Está vivo? | `GET /api/health` (200/503). Configurarlo como *health check* de la plataforma y en un monitor externo de uptime. |
| ¿Qué versión corre? | `GET /api/version` |
| Logs | Consola en JSON (`appsettings.Production.json`): arranque, migraciones aplicadas, advertencias del seed, excepciones no controladas (con traza **solo** en el log, nunca en la respuesta). No se registran contraseñas, cookies ni tokens. |
| Rendimiento | PERF-01 en cada corrida de CI (resumen del run) y `scripts/perf-check.sh` en local. |

## 8. Seguridad del repositorio (recomendado, lo configura un admin del repo)

- *Branch protection* en `main`: PR obligatorio, checks de CI obligatorios (API, SPA, E2E, Imagen), sin `force push`.
- *Environment* `production` con revisores obligatorios.
- Dependabot o revisión semanal de `npm audit` / `dotnet list package --vulnerable` (CI ya falla con vulnerabilidades altas).

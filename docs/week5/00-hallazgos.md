# Hallazgos (Day 5: Week 2 → Day 6)

**Grupo 1** · Profile A · Responsable de notas: **Fernando** · Revisa: **Diego** · Convierte en cambios: **Luis**

> Igual que en semanas anteriores: la sección A tiene evidencia (commit, prueba o archivo); la sección C es para comentarios del profesor u otros grupos y **no se inventa**.

## A. Estado de los hallazgos abiertos de Week 2

| # (Week 2) | Hallazgo | Acción en Day 5 | Evidencia | Estado |
|---|---|---|---|---|
| H-02 | El discurso de `Version` no coincidía con el código | Fila agregada en ADR-001 (pantalla vieja = `ReservationTransitions`; carrera = `xmin`) | ADR-001, historial | Cerrado (falta que todos lo expliquen igual en la defensa) |
| H-03 / S-01 | Transición + History Event duplicados en dos controllers (disparador de ADR-001) | `ReservationTransitions.Apply` y `CreatedEvent`; los controllers ya no arman el evento | `cbe716e`; UT-LIFE-02; ADR-001 historial | **Corregido** — el equipo debe confirmar la decisión |
| H-05 | AC-10 con interceptor no probaba el rollback real | Fila en ADR-001 | ADR-001 historial | Cerrado |
| H-06 / S-03 | Sin migraciones | ADR-003: migraciones + baseline + gate en CI | `7358571`; IT-DATA-03 | **Corregido** |
| H-07 / S-07 | `ReservationMapping` no está en ADR-001 | Propuesta: aceptarlo como helper de solo proyección (fila en ADR-001) | ADR-001 historial | **Pendiente de aprobación del equipo** |
| S-09 | PERF-01 sin script | `PerformanceTests` (CI) + `scripts/perf-check.sh` (local) | `1a56681`; ver `03-pruebas-y-evidencia.md` | **Corregido** |
| S-10 | Accesibilidad solo revisada en código | Sigue pendiente MAN-A11Y-01 (con teclado, por una persona) | — | Abierto |

## B. Hallazgos nuevos (Day 5)

| # | Hallazgo | Evidencia | Requisito | Severidad | Acción | Estado |
|---|---|---|---|---|---|---|
| H5-01 | **Dependencias con vulnerabilidades conocidas.** NuGet: `System.Text.Json` 8.0.4 y `Microsoft.Extensions.Caching.Memory` 8.0.0 (High) en el API; `SSH.NET` (High, solo pruebas). npm: 8 avisos en el SPA (2 críticos en herramientas de prueba; `react-router` moderado en el bundle) y 2 altos en E2E. | `dotnet list package --vulnerable`, `npm audit` del 30 nov 2026 | NFR-SEC-002 | Alta | Actualizar a versiones corregidas + gates en CI | Corregido (`7358571`, `46f007d`) |
| H5-02 | Un body grande (100 KB) respondía **500 `server-error`** en vez de un error del cliente. | `curl` en local antes del arreglo | FR-ERR-001 | Media | Límite de 64 KB y `BadHttpRequestException` → 413 `validation` | Corregido; IT-SEC-03 |
| H5-03 | **Regresión de React Router 7** (actualizado por H5-01): el radio del filtro de la cola de Staff no se marcaba al instante. **La detectó E2E-01** antes de subir el cambio. | Corrida local de Playwright: `locator.check: Clicking the checkbox did not change its state` | FR-RES-004, NFR-USAB-001 | Media | Estado local del filtro sincronizado con la URL | Corregido (`46f007d`); E2E-01 pasa |
| H5-04 | Al cambiar el filtro de estado se seguían viendo (atenuadas) filas **del filtro anterior** hasta que llegaba la respuesta: la lista decía "Reservadas" y mostraba otras. | E2E-01 encontró 4 filas del mismo item con el filtro "Reservadas" | FR-RES-004, BR-RES-007 | Baja | Las listas de reservas no muestran datos de otro filtro (`keepPreviousData: false`) y marcan `aria-busy` | Corregido (`46f007d`) |
| H5-05 | `global.json` tenía `rollForward: latestMajor`: un SDK 9/10 podía compilar en vez del 8; los scripts aceptaban Node 18 aunque Vite 8 pide 20.19. | `global.json`, `scripts/run-local.*` | NFR-CI-001, NFR-DOC-001 | Baja | `latestFeature`, `.nvmrc`, `engines`, scripts y `docs/correr-local.md` actualizados | Corregido |
| H5-07 | `scripts/run-local.sh` (PostgreSQL instalado) **no arrancaba si el repo estaba clonado en una carpeta profunda**: ponía el socket Unix dentro del repo y macOS no acepta rutas de socket de más de 103 bytes. Lo encontró el ensayo de clon limpio (DOC-01). | `.local/postgres.log`: "Unix-domain socket path … is too long" | NFR-DOC-001, AC-13 | Media | El script ya no crea socket Unix (todo va por TCP a localhost) | Corregido; smoke test OK desde el clon limpio |
| H5-08 | En macOS, el mismo script fallaba si la terminal no tenía `LC_ALL` ("postmaster became multithreaded during startup"). | `.local/postgres.log` | NFR-DOC-001, AC-13 | Baja | `LC_ALL=C` por defecto solo para `pg_ctl` | Corregido; smoke test OK |
| H5-09 | **En Vercel la sesión se perdía**: el API corre en varias instancias y cada una tenía sus propias llaves de Data Protection; una cookie emitida por una instancia daba 401 en otra (8 de 24 peticiones en paralelo; E2E mostraba "Tu sesión terminó"). En local y CI no se veía porque hay una sola instancia. | Prueba con `curl` en paralelo contra producción; logs de Vercel | FR-AUT-001, NFR-SEC-002 | **Alta** | Llaves en la BD (`celd.DataProtectionKeys`, migración `DataProtectionKeys`); la primera llave se crea en el arranque bajo candado | Corregido (`3e68448`); IT-SEC-04; 4 procesos locales y 80/80 peticiones en producción |
| H5-10 | **Supabase rechazaba conexiones** (`EMAXCONNSESSION … pool_size: 15`): el session pooler admite 15 clientes y varias instancias lo agotaban → 500 y `/api/health` Unhealthy; después de un redeploy, las instancias nuevas no arrancaban. | Logs de Vercel (118 errores en 15 min) | NFR-REL-002, NFR-DEP-001 | **Alta** | Peticiones por el transaction pooler (`Database__RuntimePort=6543`, pool de 10, sin reset de sesión); arranque por el session pooler sin pool y con reintentos; candado de PostgreSQL para migrar y sembrar una sola vez | Corregido (`a4b8e5d`, `d6dcc12`); UT-CFG-01, IT-DATA-04; 20/20 en arranque en frío y 40/40 en paralelo en producción |
| H5-11 | El primer `scripts/vercel-set-connection.sh` **imprimía la URI (con la contraseña) en un error** cuando la URI venía mal pegada. | Terminal durante la configuración | NFR-SEC-002 | Alta | El script ya no imprime nunca la entrada; pide la contraseña aparte. Se pidió **cambiar la contraseña de la BD**; **falta confirmar** que se cambió (si no, cambiarla y volver a correr el script). | Corregido el script; rotación pendiente de confirmar |
| H5-12 | `vercel env add … preview` pregunta la rama y consumía el valor enviado por la tubería: la variable de preview no se guardaba bien. | Salida de la CLI | NFR-DEP-001 | Baja | La conexión a la BD solo se configura para producción (un preview no debe usar la BD de producción). Las contraseñas demo de preview quedaron; borrarlas requiere aprobación en el panel. | Mitigado |
| H5-13 | Las primeras corridas de CI del PR #6 fallaron: (a) el gate de migraciones no tenía cadena de conexión en el runner (en local la daban los user secrets); (b) IT-SEC-03 daba 400 porque el TestServer no aplica el límite de Kestrel; (c) IT-DATA-03 simulaba la BD vieja con el modelo actual. | Runs 46541918700 y 46542271566 | NFR-CI-001, FR-ERR-001, DR-005 | Media | Cadena ficticia en el gate; el API rechaza con 413 por `Content-Length` en cualquier servidor; simulación con el modelo de InitialCreate | Corregido (`0eacf23`, `89f9c19`); [run 46542723506](https://github.com/diegoaguayooo/celd/actions/runs/46542723506) en verde |
| H5-06 | El token OAuth usado para subir cambios no tiene el permiso `workflow`: GitHub rechazó el push que cambia `ci.yml`. | `git push` rechazado el 30 nov 2026 | NFR-CI-001 | Baja (operativo) | La persona que sube el PR renueva el permiso (`gh auth refresh -s workflow`) | Cerrado (permiso renovado; PR #6 subido) |

## C. Comentarios del profesor y de otros grupos (Day 5)

> **Pendiente de completar por el equipo.** Anotar quién lo dijo, qué dijo y qué se hizo. No llenar con suposiciones.

| # | Quién | Comentario | Requisito | Acción | Re-run (run y SHA) |
|---|---|---|---|---|---|
| D5-01 | | | | | |
| D5-02 | | | | | |

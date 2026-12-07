# Revisión de vacíos explotables y hardening (4 dic 2026)

**Grupo 1** · Revisa: Luis (con Claude Code) · Base: `main` en `6b322b6` (producción en `de8b944`) · Decisión: [ADR-004](../adr/ADR-004-hardening-limites-y-sesion.md) · Cambios al SRS: [CR-01 y CR-02](03-change-requests.md)

## 1. Qué se revisó

- **API**
  - Login y logout.
  - Validación de la cookie.
  - CSRF.
  - Las acciones de Student y de Staff.
  - El catálogo.
  - Los errores.
  - El seed.
  - Las cabeceras.
- **SPA**
  - Redirecciones.
  - Puntos de XSS.
  - Manejo de errores.
- **Producción:** las cabeceras reales.

Todo contra las reglas del SRS (BR, FR-AUT, FR-ERR, NFR-SEC, NFR-REL) y del ADR-001.

## 2. Lo que ya estaba bien (sin cambios)

| Área | Evidencia |
|---|---|
| Identidad y rol | Solo de la cookie (`CurrentUser`). Ningún DTO de entrada trae `studentId` ni `role`. |
| Reserva ajena | 404, sin revelar que existe (`ReservationsController`, filtro por dueño en cada consulta). |
| Roles de Staff | `[Authorize(Roles = Staff)]` a nivel de clase. |
| CSRF | Filtro global en todo POST, login incluido. |
| Logout | Rota el SecurityStamp y la cookie se valida contra la BD en cada request. |
| Concurrencia | Índice único parcial por item y `xmin` en las transiciones. |
| Búsqueda | Largo máximo de 100/60 y comodines de LIKE escapados. |
| Body | Límite de 64 KB (413). |
| Cabeceras | HSTS, CSP, `nosniff`, `DENY` y `no-store` confirmados en producción. |
| SPA | Sin `innerHTML` ni `eval`. Después del login redirige con el estado del historial, no con la URL, así que no hay redirección abierta. |

## 3. Hallazgos y qué se hizo

| # | Hallazgo | Riesgo | Qué se hizo | Prueba |
|---|---|---|---|---|
| H6-14 | **Enumeración de usuarios por tiempo** en el login (FR-AUT-001). Medido en local: usuario existente 47.6 ms, inexistente 1.3 ms. | Media | Hash ficticio: siempre se hace el mismo trabajo PBKDF2. **Después: 47.4 ms vs 47.6 ms (diferencia −0.2 ms).** | Medición local (abajo). Sin prueba automática, porque una de tiempos sería inestable en CI. |
| H6-15 | **Sin límite de intentos** de login ni de creación de reservas. | Media | Middleware de ASP.NET Core: login 20/min por IP y crear reservas 30/min por usuario. 429 `rate-limited` con `Retry-After`. | IT-SEC-07, IT-SEC-07b, Vitest (429). En vivo: intentos 19 y 20 → 401, 21 → 429, `Retry-After: 60`. |
| H6-16 | **Sesión sin vida máxima:** la renovación deslizante la extendía para siempre. | Baja | Claim `celd:issued` y vida máxima de 8 h en `OnValidatePrincipal`. | IT-SEC-08 |
| H6-17 | **Un Student puede reservar todo el catálogo** y bloquearlo, porque `Reserved` no vence. | Media | **CR-01:** límite configurable, **apagado** hasta que el profesor lo apruebe. El límite de creación (H6-15) frena el abuso por script mientras tanto. | IT-RES-12, IT-RES-12b |
| H6-18 | **No hay plazo de recogida ni fecha de devolución.** | Media | **CR-02** propuesto, sin implementar: fuera de alcance (§1.2) y necesita una transición nueva (BR-RES-003). | — |
| — | Producción arrancaba aunque una contraseña demo configurada fuera débil. | Baja | Fail fast con menos de 12 caracteres. | UT-CFG-02 |
| — | Faltaban `Cross-Origin-Resource-Policy` y `Cross-Origin-Opener-Policy` en el API. | Baja | Agregadas. | IT-SEC-09 |

**Medición local de H6-14** (4 dic 2026). Los dos API corrían sobre la misma base local: `main` en el puerto 5099 y esta rama en el 5080. Mediana de 8 logins con contraseña incorrecta:

| Código | Usuario existente | Usuario inexistente | Diferencia |
|---|---|---|---|
| `main` (antes) | 47.6 ms | 1.3 ms | 46.3 ms |
| Esta rama (después) | 47.4 ms | 47.6 ms | −0.2 ms |

## 4. Riesgos que quedan (aceptados, con razón)

- **Límite de intentos por instancia.** Con varias instancias en Vercel el tope efectivo se multiplica. Un límite distribuido necesita Redis o escrituras en la BD (ADR-004).
- **Listas sin paginar en el servidor** (`/api/reservations/mine` y la cola de Staff). El crecimiento queda acotado por el límite de creación. Paginar cambia el contrato; queda como candidato para el Day 7.
- **El rol vive en la cookie** hasta que vence o hasta que rota el SecurityStamp. Hoy los roles solo cambian por seed, que no cambia roles.
- **Una reserva `Reserved` puede bloquear un item para siempre.** Se resuelve con CR-02.

## 5. Pruebas ejecutadas (local)

- **API:** 147 de 147 contra **PostgreSQL 16 real** (local, no InMemory): las 140 de antes y 7 nuevas. Se usó un cambio temporal al fixture, que no se subió, para usar el PostgreSQL local en vez de Testcontainers, porque en esta máquina no hay Docker. La evidencia que cuenta es el run de CI del PR.
- **SPA:** Vitest 25 de 25.

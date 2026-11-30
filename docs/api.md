# Contrato del API de CELD

**Grupo 1** · SRS v1.1.1 · Fuente: `server/Celd.Api/Controllers/`, `Contracts/Dtos.cs`, `Program.cs`. Este documento describe el código de esta revisión; si cambia un endpoint, se actualiza aquí en el mismo PR (NFR-DOC-001).

## Reglas generales

| Tema | Regla |
|---|---|
| Base | Todo vive bajo `/api` en el **mismo origen** que el SPA (proxy de Vite en local, rewrites en producción; ADR-002). No hay CORS: el navegador nunca llama al API desde otro origen. |
| Formato | JSON (`application/json`), nombres en camelCase. Fechas en UTC ISO 8601 (`...Z`); el SPA las muestra en la hora local (Q-14). |
| Sesión | Cookie `celd.auth` (HttpOnly, SameSite=Lax, Secure en producción), 60 min con expiración deslizante. Se valida contra la BD en cada petición (`SecurityStamp`, FR-AUT-002). **Sin JWT.** |
| Identidad | El usuario y su rol salen **solo** de la cookie. Ningún body acepta `studentId`, `userId` ni `role` (BR-AUT-001); si se mandan, se ignoran (IT-AUT-03). |
| CSRF | Todo `POST` (incluido el login) necesita el header `X-CSRF-TOKEN` con el token de `GET /api/auth/csrf`. Hay que pedir un token nuevo después de login y de logout. Sin token → 403. |
| Límite | Body máximo 64 KB → si no, **413** (`type: validation`). |
| Caché | Todas las respuestas llevan `Cache-Control: no-store` (el estado del servidor manda, BR-RES-007). |
| Cabeceras | `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'`; HSTS en producción. |
| Borrado | No existe ningún `DELETE` (BR-RES-008). |

## Errores (FR-ERR-001)

Todos los errores son **ProblemDetails** (`application/problem+json`) con un `type` estable. Nunca incluyen trazas, nombres de excepción ni datos de otro usuario.

```json
{ "type": "conflict", "title": "El item no está disponible.", "status": 409 }
```

| Estado | `type` | Cuándo |
|---|---|---|
| 400, 405, 413 | `validation` | Body inválido o demasiado grande, filtro desconocido, método no permitido |
| 401 | `unauthenticated` | Sin sesión, sesión cerrada o cookie copiada después del logout; credenciales inválidas (mensaje genérico) |
| 403 | `forbidden` | Rol sin permiso, o falta el token CSRF |
| 404 | `not-found` | No existe, **o es la reserva de otro Student** (no se revela que existe; Q-06) |
| 409 | `conflict` | Item no disponible, transición ilegal o repetida, pantalla vieja, carrera perdida |
| 500 | `server-error` | Error inesperado; nunca deja un cambio parcial (BR-RES-004) |

## Endpoints

### Operación (públicos, sin datos sensibles)

| Método y ruta | Respuesta | Notas |
|---|---|---|
| `GET /api/health` | `200 {"status":"Healthy"}` o `503 {"status":"Unhealthy"}` | Comprueba el API y la conexión a la BD. Para la plataforma y el smoke test. |
| `GET /api/version` | `200 {"sha":"<commit>","environment":"Production"}` | Commit exacto del release (AC-15). En local dice `"dev"`. |

### Autenticación (FR-AUT-001–003)

| Método y ruta | Quién | Body | Éxito | Errores |
|---|---|---|---|---|
| `GET /api/auth/csrf` | Cualquiera | — | `200 {"token":"..."}` | — |
| `POST /api/auth/login` | Cualquiera | `{"userName":"student1","password":"..."}` (máx. 60 / 200 caracteres) | `200 MeResponse` + cookie `celd.auth` | 400, 401 (mismo mensaje si falla el usuario o la contraseña), 403 sin CSRF |
| `POST /api/auth/logout` | Con sesión | — | `204`; rota el `SecurityStamp` (una copia de la cookie deja de servir) | 401, 403 |
| `GET /api/auth/me` | Con sesión | — | `200 MeResponse` | 401 |

`MeResponse`: `{ "id": "guid", "displayName": "Student One", "role": "Student" | "Staff" }`

### Catálogo (FR-CAT-001–003, público)

| Método y ruta | Parámetros | Éxito | Errores |
|---|---|---|---|
| `GET /api/equipment` | `search` (opcional, ≤100, sin distinguir mayúsculas; `%` y `_` son literales), `category` (opcional, ≤60) | `200 EquipmentSummary[]` ordenado por nombre; `[]` si no hay coincidencias | 400 |
| `GET /api/equipment/{id}` | — | `200 EquipmentDetail` | 404 |

`EquipmentSummary`: `{ id, assetCode, name, category, available }` · `EquipmentDetail`: lo mismo + `description`.
`available` se **calcula** de las reservas activas en cada petición (DR-006); no hay columna guardada.

### Reservas del Student (FR-RES-001–003, 007) · solo rol `Student`

| Método y ruta | Body | Éxito | Errores |
|---|---|---|---|
| `POST /api/reservations` | `{"equipmentItemId":"guid"}` | `201 ReservationDetail` (`Reserved`, con evento `Created`) + `Location` | 400, 401, 403 (Staff o sin CSRF), 404 (item no existe), **409** (no disponible o ganó otra petición; BR-RES-002) |
| `GET /api/reservations/mine` | — | `200 ReservationSummary[]` del usuario de la sesión, más nuevas primero | 401, 403 |
| `GET /api/reservations/{id}` | — | `200 ReservationDetail` con historial | 401, 403, **404** (no existe o es de otro Student) |
| `POST /api/reservations/{id}/cancel` | — | `200 ReservationDetail` (`Cancelled`) | 401, 403, 404, **409** (no está `Reserved`, o cambió mientras tanto) |

### Cola de Staff (FR-RES-004–007) · solo rol `Staff`

| Método y ruta | Parámetros | Éxito | Errores |
|---|---|---|---|
| `GET /api/staff/reservations` | `status` (opcional: `Reserved`, `CheckedOut`, `Cancelled`, `Returned`) | `200 ReservationSummary[]` de todos, más nuevas primero | 400 (estado desconocido), 401, 403 |
| `GET /api/staff/reservations/{id}` | — | `200 ReservationDetail` | 401, 403, 404 |
| `POST /api/staff/reservations/{id}/pickup` | — | `200 ReservationDetail` (`CheckedOut`) | 401, 403, 404, **409** (no está `Reserved`) |
| `POST /api/staff/reservations/{id}/return` | — | `200 ReservationDetail` (`Returned`) | 401, 403, 404, **409** (no está `CheckedOut`) |

`ReservationSummary`: `{ id, equipmentItemId, assetCode, equipmentName, studentDisplayName, status, isActive, createdAtUtc }`
`ReservationDetail`: lo mismo + `history: [{ eventType, resultingStatus, actorDisplayName, occurredAtUtc }]` en orden cronológico.
`eventType` ∈ `Created`, `Cancelled`, `PickedUp`, `Returned`.

## Transiciones legales (BR-RES-003)

Solo hay tres; cualquier otra combinación de (estado, acción, rol) responde 409 sin History Event. Fuente única: `Domain/ReservationTransitions.cs`.

```mermaid
stateDiagram-v2
    [*] --> Reserved: POST /api/reservations (Student)
    Reserved --> CheckedOut: POST …/pickup (Staff)
    Reserved --> Cancelled: POST …/cancel (Student dueño)
    CheckedOut --> Returned: POST …/return (Staff)
    Cancelled --> [*]
    Returned --> [*]
```

Cada transición aceptada guarda el cambio de estado y su History Event en **un solo `SaveChanges`** (BR-RES-004).

## Ejemplo con `curl` (local)

```bash
B=http://localhost:5080; J=$(mktemp)
T=$(curl -s -b $J -c $J $B/api/auth/csrf | sed -E 's/.*"token":"([^"]+)".*/\1/')
curl -s -b $J -c $J -H "X-CSRF-TOKEN: $T" -H 'Content-Type: application/json' \
  -d '{"userName":"student1","password":"<tu-contraseña>"}' $B/api/auth/login
T=$(curl -s -b $J -c $J $B/api/auth/csrf | sed -E 's/.*"token":"([^"]+)".*/\1/')   # token nuevo tras el login
curl -s -b $J $B/api/reservations/mine
```

# Base de datos de CELD

**Grupo 1** · PostgreSQL 16 · EF Core 8 + Npgsql · Fuente: `server/Celd.Api/Data/` (modelo en `CeldDbContext.cs`, migraciones en `Data/Migrations/`, ADR-003).

## Dónde vive

- Todas las tablas están en el schema **`celd`**, no en `public` (Supabase expone `public` por su API REST; ADR-002).
- El historial de migraciones también está en `celd."__EFMigrationsHistory"`.
- El API aplica las migraciones al arrancar (`Database__MigrateOnStartup`, `true` por defecto).

## Diagrama

```mermaid
erDiagram
    EquipmentItems ||--o{ Reservations : "se reserva en"
    Users ||--o{ Reservations : "Student dueño"
    Reservations ||--|{ ReservationHistoryEvents : "tiene"
    Users ||--o{ ReservationHistoryEvents : "actor"

    EquipmentItems {
        uuid Id PK
        varchar32 AssetCode UK "único (DR-001)"
        varchar120 Name
        varchar60 Category
        varchar1000 Description
    }
    Users {
        uuid Id PK
        varchar60 UserName UK
        varchar120 DisplayName
        text PasswordHash "PBKDF2 de ASP.NET Identity, nunca texto plano (DR-002)"
        varchar20 Role "Student | Staff"
        varchar64 SecurityStamp "se rota en cada logout (FR-AUT-002)"
    }
    Reservations {
        uuid Id PK
        uuid EquipmentItemId FK
        uuid StudentId FK
        varchar20 Status "Reserved | CheckedOut | Cancelled | Returned"
        timestamptz CreatedAtUtc
        xid xmin "token de concurrencia (BR-RES-006)"
    }
    ReservationHistoryEvents {
        uuid Id PK
        uuid ReservationId FK
        varchar20 EventType "Created | Cancelled | PickedUp | Returned"
        varchar20 ResultingStatus
        uuid ActorUserId FK
        timestamptz OccurredAtUtc "UTC (DR-004)"
    }
```

## Restricciones e índices

| Objeto | Definición | Para qué |
|---|---|---|
| `ux_reservations_one_active_per_item` | `UNIQUE (EquipmentItemId) WHERE Status IN ('Reserved','CheckedOut')` | **La garantía** de una sola reserva activa por item, aun con peticiones simultáneas (BR-RES-002, AC-04). El API traduce su violación (`23505`) a 409. Cancelled y Returned no cuentan, así el item se puede volver a reservar. |
| `xmin` como *row version* | Columna de sistema de PostgreSQL, cambia en cada `UPDATE` | Si dos transiciones leyeron el mismo estado, la segunda falla con `DbUpdateConcurrencyException` → 409, sin evento (BR-RES-006). |
| `IX_EquipmentItems_AssetCode` | `UNIQUE` | Código de inventario único (DR-001). |
| `IX_Users_UserName` | `UNIQUE` | Login por usuario. |
| `IX_ReservationHistoryEvents_ReservationId_OccurredAtUtc` | índice compuesto | Historial en orden cronológico por reserva. |
| Claves foráneas | `ON DELETE RESTRICT` en todas | Nada se borra en cascada; además no hay `DELETE` en el API (BR-RES-008, DR-005). |

**Disponibilidad (DR-006):** no hay columna `IsAvailable`. Un item está *Available* si no tiene una reserva `Reserved` o `CheckedOut`; se calcula en cada consulta con una subconsulta que usa el índice parcial.

**Atomicidad (BR-RES-004, AC-10):** cada creación o transición guarda la reserva y su History Event en un solo `SaveChanges` (una transacción). IT-RES-09 fuerza un fallo de PostgreSQL al insertar el evento y comprueba que el estado tampoco cambió.

## Datos iniciales (seed)

`Data/Seed.cs` corre al arrancar y **no duplica** nada (IT-DATA-01, IT-DATA-02):

| Qué | Detalle |
|---|---|
| 8 items | CAM-01, CAM-02, CAM-03 (Camera), LAP-01, LAP-02 (Laptop), PRJ-01 (Projector), MIC-01 (Audio), TRI-01 (Accessory). Solo si la tabla está vacía. |
| 3 usuarios | `student1`, `student2` (Student) y `staff1` (Staff). Cada uno solo se crea si existe su contraseña en la configuración: `Seed__Student1Password`, `Seed__Student2Password`, `Seed__StaffPassword`. Si falta, se registra una advertencia y ese usuario no se crea. |

Las contraseñas demo **nunca** están en el repo (SRS §2.3). En local las genera `scripts/run-local.*` o se ponen con `dotnet user-secrets`; en CI se generan al azar en cada corrida; en producción van como secretos de la plataforma.

## Cambiar el esquema

```bash
dotnet tool restore                                    # dotnet-ef con la versión fijada
# 1) Cambia el modelo en Data/Entities.cs o CeldDbContext.cs
dotnet ef migrations add NombreDelCambio --project server/Celd.Api --output-dir Data/Migrations
# 2) Revisa el .cs generado (¿borra columnas? ¿pierde datos?) y súbelo en el mismo PR
dotnet ef migrations script --idempotent --project server/Celd.Api   # SQL para revisar o aplicar a mano
```

CI falla si el modelo cambió y falta la migración (`dotnet ef migrations has-pending-model-changes`).

`dotnet ef` arma el host del API para encontrar el `DbContext`, así que necesita `ConnectionStrings:Celd` (de tus *user secrets* o de una variable). Para `migrations add` y `has-pending-model-changes` no se abre la BD: si no tienes user secrets, basta `ConnectionStrings__Celd="Host=localhost;Database=celd_design_time" dotnet ef …`.

## Respaldo y restauración

Ver [`docs/operaciones.md`](operaciones.md#6-respaldo-y-restauración).

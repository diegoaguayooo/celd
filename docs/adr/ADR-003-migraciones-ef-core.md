# ADR-003: Migraciones de EF Core para el esquema de la base de datos

| Campo | Valor |
|---|---|
| Estado | **Aceptado por implementación**, pendiente de confirmación del equipo (Day 5) |
| Fecha | 30 nov 2026 |
| Decisores | Luis Cátala (propone), Diego Aguayo y Fernando Colombo (revisan) |
| Requisitos afectados | DR-001–DR-005, NFR-REL-002, NFR-DEP-001 |
| Hallazgo que lo origina | H-06 (Week 2) / S-03: "no hay migraciones" |

## Contexto

Hasta Week 2 el esquema se creaba al arrancar con `GenerateCreateScript()` si `celd."Reservations"` no existía. Funcionaba para una base de datos vacía, pero **cualquier cambio del modelo después del primer despliegue no se aplicaba**, y no había forma de saber qué versión del esquema tenía una base de datos. Antes de desplegar (NFR-DEP-001) eso es un riesgo de datos.

## Decisión

1. El esquema se versiona con **migraciones de EF Core** en `server/Celd.Api/Data/Migrations/`. La primera es `InitialCreate`, generada del mismo modelo que usaba el inicializador anterior.
2. La tabla `__EFMigrationsHistory` vive en el schema `celd` (igual que las tablas; ADR-002).
3. Al arrancar, el API aplica las migraciones pendientes (`DatabaseInitializer.MigrateAsync`). Se puede desactivar con `Database__MigrateOnStartup=false` para aplicarlas como paso aparte del release.
4. **Baseline:** si una base de datos ya tiene las tablas de CELD pero no tiene historial (creada antes de este ADR), se registra `InitialCreate` como aplicada y se siguen las migraciones siguientes. No se borra ni se recrea nada. Prueba: IT-DATA-03.
5. La herramienta `dotnet-ef` queda fijada en `.config/dotnet-tools.json` (`dotnet tool restore`). CI falla si alguien cambia el modelo sin generar la migración (`dotnet ef migrations has-pending-model-changes`).

## Alternativas consideradas

| Opción | Por qué no |
|---|---|
| Seguir con `GenerateCreateScript()` | No aplica cambios a una BD existente (el problema de origen). |
| `EnsureCreated()` | En Supabase la BD ya tiene tablas en otros schemas y `EnsureCreated()` no crea nada; tampoco versiona. |
| Scripts SQL escritos a mano | Se desincronizan del modelo; las migraciones se generan del modelo y CI verifica que estén al día. |
| *Migration bundle* como paso obligatorio del pipeline | Mejor con varias instancias, pero hoy hay un solo destino sin decidir (Q-01). Queda disponible con `MigrateOnStartup=false`. |

## Consecuencias

**Positivas:** cada cambio de esquema queda versionado y revisable en el PR; las BD existentes se adoptan sin pérdida; CI detecta migraciones faltantes.

**Negativas / riesgos:**
- ~~Si arrancan varias instancias a la vez con migraciones pendientes, EF Core 8 no toma un candado: pueden competir.~~ **Resuelto** (ver historial): el arranque toma `pg_advisory_lock`, así una sola instancia migra y siembra.
- Las migraciones son **hacia adelante**. Un rollback de código a un release anterior funciona mientras el esquema sea compatible; si una migración no lo es, el rollback incluye restaurar el respaldo (ver `docs/operaciones.md`).
- Con el *transaction pooler* de Supabase (puerto 6543) las migraciones pueden fallar; usar el *session pooler* o la conexión directa (ADR-002 ya pide el session pooler).

## Verificación

- IT-DATA-03: BD creada como antes de ADR-003 → el API nuevo la adopta, conserva los datos y crea los usuarios que faltan.
- Todas las pruebas de integración (BD nueva por prueba) arrancan aplicando `InitialCreate`.
- Verificado a mano en local (30 nov 2026): una BD con 13 reservas creada por el inicializador viejo quedó con `InitialCreate` registrada y las 13 reservas intactas; una BD vacía recibió la migración, el índice parcial `ux_reservations_one_active_per_item` y el seed.

## Historial de revisiones

| Fecha | Cambio | Motivo |
|---|---|---|
| 2026-11-30 | Versión original | H-06 |
| 2026-11-30 | **Riesgo de varias instancias resuelto:** migraciones, seed y la primera llave de Data Protection corren bajo `pg_advisory_lock` en una conexión de sesión sin pool; las demás instancias esperan. Segunda migración: `DataProtectionKeys`. | H5-09, H5-10; IT-DATA-04 |

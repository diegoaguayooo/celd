# Hallazgos de la revisión (Day 2 → Day 3)

**Grupo 1** · Profile A · Responsable de notas: **Fernando** · Convierte los hallazgos en cambios: **Luis** (diagrama y ADR), **Fernando** (RTM).

> **Cómo leer este reporte.** La sección A recoge hallazgos de la **revisión interna** del diseño (el equipo con asistencia de IA), cada uno con su fuente en el repositorio. La sección B es para los comentarios del **profesor y de otros grupos en el Day 2**: el repositorio no tiene esas notas, así que **no se inventaron**; el equipo debe completarla antes de entregar.

## A. Hallazgos de la revisión interna

| # | Hallazgo | Requisito | Severidad | Acción tomada | ¿Cambia ADR-001? | Estado |
|---|---|---|---|---|---|---|
| H-01 | Cerrar sesión borrando solo la cookie **no basta**: una copia de la cookie hecha antes del logout seguiría siendo válida hasta que expire. | FR-AUT-002 | Alta | Logout rota el `SecurityStamp` del usuario y `OnValidatePrincipal` lo compara con la BD en cada request. Se agregó la prueba IT-AUT-02 con **cookie copiada** y la pregunta Q-17. | No (es parte de la decisión 7 desde el Day 1) | Incorporado al diseño |
| H-02 | Un chequeo `AnyAsync` antes del `INSERT` **no garantiza** "una sola reserva activa": dos peticiones simultáneas pasan el chequeo a la vez. | BR-RES-002, AC-04 | Alta | La garantía pasa a la BD: índice único parcial. El chequeo previo se queda solo para el mensaje. | Sí, es la decisión 3 | Incorporado al diseño |
| H-03 | Probar concurrencia con EF Core InMemory o SQLite daría **falsa confianza**: no se comportan como PostgreSQL con índices filtrados ni con transacciones. | NFR-REL-001, AC-04, AC-10 | Alta | Pruebas de integración con PostgreSQL real en Testcontainers, en local y en CI. | Sí, decisión 9 | Incorporado al diseño |
| H-04 | Profile A tiende a **duplicar** la lógica de transición y la creación del History Event en varios controllers. | BR-RES-003, BR-RES-004 | Media | Helper `ReservationTransitions` + criterio escrito en ADR-001: si aparece duplicado en más de un controller, se adoptan domain methods. | Define el disparador de revisión | Vigilado: revisar al implementar |
| H-05 | Supabase expone el schema `public` por su API REST automática. | NFR-SEC-001 | Media | Tablas en el schema `celd` (`HasDefaultSchema("celd")`). Supabase solo como PostgreSQL. **No se usa Supabase Auth.** | No (ADR-002) | Incorporado al diseño |
| H-06 | El despliegue Vercel + Supabase **no está aprobado** como equivalente de Azure, y el Container runtime de Vercel está en Beta. | NFR-DEP-001, AC-15 | Alta | ADR-002 con plan B (mismo `Dockerfile` en Render o Azure). AC-15 queda **Bloqueado** en el RTM. | No (ADR-002) | Abierto (Q-01) |
| H-07 | Faltan el *instructor environment sheet* y el *Studio Experiment Protocol*. | §2.2 | Media | Suposición: .NET 8, Node 20, PostgreSQL. Si cambian, se ajustan `global.json`, CI y la imagen de pruebas. | No | Abierto (Q-02, Q-03) |
| H-08 | Ante una reserva ajena, 403 confirmaría que el Id existe. | BR-AUT-002 | Baja | Se responde **404**. El equipo lo confirmó. | No | Cerrado (Q-06) |
| H-09 | Forzar una falla de persistencia para AC-10 necesita un mecanismo definido de antemano. | BR-RES-004, AC-10 | Media | Interceptor de EF Core en el host de pruebas que lanza una excepción en `SaveChanges` (IT-RES-09). | No | Plan definido |

## B. Comentarios del Day 2 (profesor y otros grupos)

> **Pendiente de completar por el equipo.** Anotar quién lo dijo, qué dijo y qué se decidió. No llenar con suposiciones.

| # | Quién | Comentario | Requisito | Acción acordada | ¿Cambia ADR-001 o el diagrama? |
|---|---|---|---|---|---|
| D2-01 | | | | | |
| D2-02 | | | | | |
| D2-03 | | | | | |
| D2-04 | | | | | |

## C. Checklist para el Day 3

Según el guide, después de la discusión: revisar el diagrama y ADR-001 conservando la decisión original visible, actualizar el RTM y preparar la defensa de la revisión.

| Tarea | Responsable | Estado |
|---|---|---|
| Pasar los comentarios del Day 2 a la sección B | Fernando | Pendiente |
| Revisar el diagrama (`docs/diagrams/arquitectura.mmd` + PNG) si algún hallazgo lo cambia | Luis | Pendiente |
| ADR-001: agregar una fila en "Historial de revisiones" por cada cambio, sin borrar la decisión original | Luis | Pendiente |
| Actualizar el RTM con los cambios | Fernando | Pendiente |
| Copiar las respuestas del profesor a `02-preguntas-srs.md` | Diego | Pendiente (no hay respuestas todavía) |
| Cada miembro practica la explicación de la revisión | Todos | Pendiente |

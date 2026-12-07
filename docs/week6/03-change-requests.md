# Change Requests al SRS v1.1.1 (propuestos, 4 dic 2026)

**Grupo 1** · Propone: Luis · Aprueba: **el profesor**. Mientras no se aprueben, el SRS v1.1.1 sigue mandando y nada de esto cambia el comportamiento en producción.

Por qué son CR y no cambios directos: CLAUDE.md prohíbe debilitar o reinterpretar el SRS para que algo quepa. El SRS deja fuera las fechas de vencimiento (§1.2: *"overdue rules, due dates, renewals"*). Un límite por Student agrega una excepción nueva a UC-002, y el vencimiento automático necesita una transición que BR-RES-003 no permite (*"No other transition shall be accepted"*).

## CR-01: Límite de reservas activas por Student

| Campo | Valor |
|---|---|
| Estado | **Aprobado** (7 dic 2026) y encendido en producción con `Reservations__MaxActivePerStudent=3` |
| Motivo | Hoy un solo Student puede reservar todo el catálogo y bloquearlo indefinidamente, porque una reserva `Reserved` no vence y solo su dueño puede cancelarla. Q-04 (Day 1) preguntó si había límite por Student; la respuesta del profesor no está registrada. |
| Estándar de referencia | Los préstamos de equipo en bibliotecas y centros de medios universitarios suelen limitar a pocos items activos a la vez (2 a 5 según el tipo). Se propone **3**. |

**Cambios propuestos al SRS:**
- **BR-RES-009 (nueva):** *"A Student may hold at most N Active Reservations at a time (N configurable, default 3). A request that would exceed N shall be refused with a controlled conflict result and shall not create a Reservation or History Event."*
- **UC-002, nueva excepción E5.3:** el Student ya tiene N reservas activas. El servidor rechaza la operación con un conflicto y el cliente lo muestra sin decir que la reserva se hizo.
- **AC-03:** agregar *"…siempre que el Student tenga menos de N reservas activas"*. **Nuevo AC-17:** *"Con N alcanzado, una reserva más se rechaza (409) aunque el item esté Available; al cancelar o devolver una, se puede reservar otra; con solicitudes simultáneas del mismo Student nunca se pasa de N."*

**Implementación (ya hecha, apagada):**
- **Dónde:** `ReservationsController.Create`.
- **Cómo:** con N > 0, se cuenta dentro de una transacción con `pg_advisory_xact_lock` por Student, para que dos reservas simultáneas no pasen el límite entre las dos. Si se pasa: 409 `conflict` con *"Ya tienes N reservas activas; el máximo es N"*.
- **Pruebas:** IT-RES-12 (apagado no limita; con N = 2 la tercera es 409 y al cancelar se libera) e IT-RES-12b (N = 1 y 6 reservas simultáneas: exactamente 1 éxito).
- **Para activarlo:** con el CR aprobado, poner `Reservations__MaxActivePerStudent=3` en Vercel, redesplegar y correr DEP-01. Actualizar el RTM con BR-RES-009 y AC-17.

## CR-02: Plazo de recogida y fecha de devolución

| Campo | Valor |
|---|---|
| Estado | **Aprobado** (7 dic 2026) e implementado (PR #24, [ADR-007](../adr/ADR-007-cr-02-vencimiento-y-devolucion.md)). Encendido en producción con `Reservations__PickupWindowHours=48` y `Reservations__LoanDays=7`. Cambia BR-RES-003 y §1.2 ([SRS v1.2](../srs/CELD-SRS-v1.2-cambios.md)) |
| Motivo | Una reserva que nadie recoge bloquea el item para siempre, y no hay forma de saber qué préstamo está atrasado. |
| Estándar de referencia | Ventana de recogida de 24 a 48 h para equipo reservado; préstamo de 3 a 7 días según la categoría; avisos de atraso al personal. |

**Cambios propuestos al SRS:**
- **§1.2:** sacar *"due dates"* de la lista "fuera de alcance". *Fines, fees, renewals* y notificaciones siguen fuera.
- **BR-RES-010 (nueva):** una reserva `Reserved` que no se recoge en **48 h** pasa a `Cancelled` con un History Event cuyo actor es *System*. **Esto cambia BR-RES-003:** agrega la transición `Reserved → Cancelled (System, por vencimiento)`.
- **BR-RES-011 (nueva):** al registrar el pickup se fija una fecha de devolución, **7 días** después. Un préstamo `CheckedOut` con la fecha pasada se muestra como *Atrasado* a Staff y al Student. Es un dato calculado y **no** es un estado nuevo, así que no hay transición extra.
- **DR-003 / DR-004:** guardar `PickupDeadlineUtc` y `DueAtUtc` en la reserva; el actor *System* en el historial.

**Diseño (implementado en el PR #24, ADR-007):**
- **Dónde vive la transición:** dentro de `ReservationTransitions`, con un `ReservationAction.Expire` cuyo único actor permitido es System.
- **Cuándo se aplica:** la expiración se calcula al consultar o al reservar (*lazy*), en la misma transacción que la operación. En Vercel no hay procesos en segundo plano; `pg_cron` en Supabase sería la alternativa.
- **Pruebas:** con PostgreSQL real y un reloj inyectable para poder simular el paso del tiempo.

## Cómo se pide la aprobación

Presentar CR-01 y CR-02 en la discusión del Day 6 o del Day 7, anotar la respuesta en la sección B de `docs/week6/00-hallazgos-day6.md` y, si se aprueban, versionar el SRS (v1.2) con el texto de arriba.

## Estado al 7 dic 2026: aprobados y encendidos

| CR | Variable | Valor propuesto | Pruebas | Encendido en producción |
|---|---|---|---|---|
| CR-01 | `Reservations__MaxActivePerStudent` | 3 | IT-RES-12, IT-RES-12b | **Sí**, desde el release que despliega el PR #24 (ver release notes) |
| CR-02 | `Reservations__PickupWindowHours`, `Reservations__LoanDays` | 48 y 7 | IT-RES-13 a IT-RES-16, UT-LIFE-01 | **Sí**, desde el release que despliega el PR #24 |

El feedback del Day 6 pide evaluar cupos y vencimientos *"without changing the approved SRS unless stakeholder approval is obtained"*. Por eso el código está listo y apagado. Encenderlo es cambiar tres variables y redesplegar (ADR-007, "Cómo se enciende").

**Aprobación del profesor:** **aprobados** CR-01 y CR-02. Lo reportó Luis Cátala el 7 dic 2026. Valores: cupo de 3, 48 h para recoger y 7 días de préstamo. Texto del cambio: [`docs/srs/CELD-SRS-v1.2-cambios.md`](../srs/CELD-SRS-v1.2-cambios.md).


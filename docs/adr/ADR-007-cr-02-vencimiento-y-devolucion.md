# ADR-007: Cómo se implementan CR-01 y CR-02 (cupo, vencimiento y fecha de devolución)

| Campo | Valor |
|---|---|
| Estado | **Aceptado** (7 dic 2026). CR-01 y CR-02 **aprobados por el profesor** y encendidos en producción. El valor por defecto en código sigue siendo `0` (apagado), así cualquier entorno nuevo empieza con el comportamiento de la v1.1.1 hasta que se configure |
| Decisores | Luis Cátala (propone); Diego Aguayo y Fernando Colombo (revisan); el profesor aprueba los CR |
| Change Requests | [CR-01 y CR-02](../week6/03-change-requests.md) |
| Requisitos afectados (si se aprueban) | BR-RES-003 (se agrega una transición), §1.2 (*due dates*), UC-002, UC-004, AC-03 y los nuevos BR-RES-009/010/011 y AC-17 |
| Relación | El disparador de ADR-001: "se adoptarían domain methods con una 4.ª transición" |

## Contexto

El feedback del Day 6 pidió analizar el abuso de las reglas: acaparar equipo, reservar y cancelar en bucle, y no recoger lo reservado. También pidió evaluar cupos y vencimientos **sin cambiar el SRS aprobado sin la aprobación del profesor**. El equipo pidió dejar CR-01 y CR-02 listos para activarse.

## Decisión

1. **Todo detrás de configuración, apagado por defecto.** Con su valor por defecto (`0`), el comportamiento es exactamente el del SRS v1.1.1. Lo prueban IT-RES-12 e IT-RES-13.

   | Variable | CR | Qué hace |
   |---|---|---|
   | `Reservations__MaxActivePerStudent` | CR-01 | Cupo de reservas activas por Student (propuesto: 3). Pasado el cupo: 409 `conflict` |
   | `Reservations__PickupWindowHours` | CR-02 | Horas para recoger (propuesto: 48). Después, la reserva vence |
   | `Reservations__LoanDays` | CR-02 | Días de préstamo desde el pickup (propuesto: 7). Después, el préstamo sale como "Atrasado" |

2. **El vencimiento es una transición más, no un atajo.** Se agrega a la tabla `Legal` de `ReservationTransitions`: `(Reserved, Expire, System) → Cancelled`, con evento `Expired`.
   - Solo la aplica el sistema. UT-LIFE-01 comprueba que ningún Student ni Staff puede usarla.
   - Estado y History Event van en un solo `SaveChanges` (BR-RES-004).
   - Una reserva vencida es `Cancelled`. **No hay estado nuevo**, así que el índice único parcial y la disponibilidad calculada (DR-006) no cambian.
3. **Se aplica al consultar (*lazy*).** El atributo `[ExpireOverdueReservations]` está a nivel de clase en los controllers de reservas, Staff y catálogo. Antes de cada acción vence lo que ya pasó su plazo.
   - Vercel no tiene procesos en segundo plano, así que la regla se aplica cuando alguien mira.
   - Con la regla apagada no hace ninguna consulta.
   - Si dos peticiones vencen a la vez la misma reserva, `xmin` deja ganar a una y la otra sigue sin error.
4. **Los plazos se guardan en la reserva:** `PickupDeadlineUtc` al crear y `DueAtUtc` al registrar el pickup.
   - Así, cambiar la configuración no cambia las reglas de reservas ya hechas.
   - Las reservas creadas con la regla apagada no tienen plazo y **no vencen de forma retroactiva**.
   - La migración `ReservationDeadlines` solo agrega columnas nulas. El código anterior sigue funcionando, así que el rollback es seguro.
5. **"Atrasado" es un dato calculado** (`IsOverdue`: `CheckedOut` con la fecha de devolución vencida), no un estado. Lo ven Staff y el Student en texto, no solo con color (NFR-USAB-001).
6. **El actor `System`** es un usuario técnico (`sistema`, rol `System`). Se crea solo con la regla encendida. Su contraseña es aleatoria y no se guarda, y el login lo rechaza por su rol (IT-RES-16).
7. **No se adoptan domain methods todavía.** La 4.ª transición cabe en la tabla existente y en `Apply`, sin duplicar lógica. Por eso el disparador de ADR-001 se evalúa y se descarta por ahora: la regla sigue en un solo lugar.

## Alternativas

| Opción | Por qué no |
|---|---|
| Cron de Vercel o `pg_cron` que vence cada hora | El plan Hobby de Vercel solo corre cron una vez al día; `pg_cron` pondría lógica de negocio fuera del código y de las pruebas. Queda como mejora: un barrido programado además del *lazy* |
| Estado nuevo `Expired` u `Overdue` | Cambia el ciclo de vida del SRS (§3.1) más de lo necesario y obliga a tocar el índice, la disponibilidad y la SPA |
| Calcular los plazos desde `CreatedAtUtc` y la hora del pickup, sin columnas | Cambiar la configuración cambiaría reservas ya hechas, y las viejas vencerían de golpe al encender la regla |
| Encender todo sin el CR aprobado | Contradice el SRS v1.1.1, CLAUDE.md y el feedback del profesor |

## Pruebas (PostgreSQL real)

| ID | Qué demuestra |
|---|---|
| UT-LIFE-01 | La matriz completa: 4 transiciones legales; `Expire` solo con rol `System` |
| IT-RES-12, IT-RES-12b | CR-01: apagado no limita; encendido, el cupo se respeta incluso con reservas simultáneas |
| IT-RES-13 | CR-02 apagado: sin plazo, nada vence, no existe el usuario técnico |
| IT-RES-14 | CR-02 encendido: la reserva no recogida vence (`Cancelled`, evento `Expired` del sistema), el item se libera, otro Student lo reserva y Staff ya no puede entregarla |
| IT-RES-15 | El pickup fija la devolución a 7 días; pasada la fecha sale "Atrasado" para Staff y para el Student; al devolverlo deja de estarlo |
| IT-RES-16 | El usuario técnico existe con la regla encendida y no puede iniciar sesión |

## Cómo se enciende (solo con el CR aprobado)

1. Anotar la aprobación del profesor (fecha y quién) en `docs/week6/03-change-requests.md` y versionar el SRS (v1.2).
2. En Vercel (producción): `Reservations__MaxActivePerStudent=3`, `Reservations__PickupWindowHours=48`, `Reservations__LoanDays=7`.
3. Redesplegar el mismo SHA y correr DEP-01. Actualizar el RTM (BR-RES-009/010/011, AC-17).
4. Para apagarlo: poner las variables en `0` y redesplegar. Los datos guardados no estorban.

## Historial

| Fecha | Cambio |
|---|---|
| 7 dic 2026 | Diseño aceptado e implementado apagado (PR #24). |
| 7 dic 2026 | El profesor aprobó CR-01 y CR-02 (lo reportó Luis). Encendidos en producción: cupo 3, 48 h y 7 días. Texto en `docs/srs/CELD-SRS-v1.2-cambios.md`. |

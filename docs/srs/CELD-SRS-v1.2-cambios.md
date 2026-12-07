# CELD SRS v1.2: cambios sobre la v1.1.1 (CR-01 y CR-02 aprobados)

**Base:** [`CELD-SRS-v1.1.1.md`](CELD-SRS-v1.1.1.md), que sigue intacto como registro. **SRS vigente = v1.1.1 + los cambios de este documento.** Todo lo que no aparece aquí no cambia.

| Campo | Valor |
|---|---|
| Change Requests | [CR-01 y CR-02](../week6/03-change-requests.md) |
| Aprobación | Aprobados por el profesor (*stakeholder*). Lo reportó Luis Cátala el 7 dic 2026 (SRS §9.3) |
| Diseño e implementación | [ADR-007](../adr/ADR-007-cr-02-vencimiento-y-devolucion.md), PR #24 |
| Impacto en la aceptación | AC-03 se precisa; se agrega AC-17 (CR-01) y AC-18 (CR-02). Los IDs existentes se conservan (§9.3) |

## Cambios

| Sección | v1.1.1 | v1.2 |
|---|---|---|
| §1.2 Fuera de alcance | *"…overdue rules, due dates, renewals…"* | Se quitan *due dates* y la parte de *overdue rules* que define CR-02. Multas, cargos, renovaciones y notificaciones siguen fuera de alcance |
| BR-RES-003 | Exactamente 3 transiciones legales | Las 3 de siempre **más** `Reserved → Cancelled` por el **Sistema** cuando vence el plazo de recogida (BR-RES-010). Ninguna otra transición se acepta |
| **BR-RES-009** (nueva, CR-01) | — | Un Student puede tener como máximo **N** reservas activas a la vez (N configurable, **3**). Una solicitud que lo supere se rechaza con un conflicto controlado y no crea reserva ni History Event |
| **BR-RES-010** (nueva, CR-02) | — | Una reserva `Reserved` que no se recoge en **48 h** pasa a `Cancelled` con un History Event cuyo actor es el Sistema. El item vuelve a estar disponible. Aplica a reservas creadas con la regla vigente |
| **BR-RES-011** (nueva, CR-02) | — | Al registrar el pickup se fija una fecha de devolución, **7 días** después. Un préstamo `CheckedOut` con la fecha vencida se muestra como **Atrasado** a Staff y al Student. Es un dato calculado: no es un estado nuevo |
| DR-003 | Reserva con Id, item, Student, estado, `CreatedAtUtc` | Más `PickupDeadlineUtc` y `DueAtUtc` (opcionales) |
| DR-004 | Actor del History Event | El actor puede ser el Sistema (usuario técnico que no puede iniciar sesión) |
| UC-002 | Excepciones E5.1 y E5.2 | Nueva **E5.3:** el Student ya tiene N reservas activas → conflicto controlado; el cliente no dice que se reservó |
| UC-004 | Pickup de una reserva `Reserved` | Una reserva vencida ya es `Cancelled`: el pickup se rechaza como cualquier transición ilegal |
| AC-03 | *"A Student reserves an Available Item…"* | *"…siempre que tenga menos de N reservas activas."* |
| **AC-17** (nuevo) | — | Con N alcanzado, una reserva más se rechaza (409) aunque el item esté Available; al cancelar o devolver una, se puede reservar otra; con solicitudes simultáneas del mismo Student nunca se pasa de N |
| **AC-18** (nuevo) | — | Una reserva no recogida en el plazo pasa a `Cancelled` con su evento del Sistema y el item se libera; el pickup fija la fecha de devolución; un préstamo vencido se muestra como Atrasado y deja de estarlo al devolverse |

## Configuración en producción

`Reservations__MaxActivePerStudent=3`, `Reservations__PickupWindowHours=48`, `Reservations__LoanDays=7` (`docs/operaciones.md` §2). Para volver a la v1.1.1: poner las tres en `0` y redesplegar.

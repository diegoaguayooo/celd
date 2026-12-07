# ADR-005: Filtro de propiedad de reservas centralizado (`CurrentUser.OwnedBy`)

| Campo | Valor |
|---|---|
| Estado | **Aceptado** (7 dic 2026) |
| Decisores | Luis Cátala (propone), Diego Aguayo y Fernando Colombo (revisan en el PR) |
| Origen | Feedback del profesor al Day 6: *"repeated ownership filtering in controllers remains a maintenance risk. Consolidate authorization-sensitive queries where justified and add regression tests"* |
| Requisitos | BR-AUT-002, NFR-SEC-001, AC-05 |
| Relación | Agrega una pieza a ADR-001 §2 (helpers compartidos). No cambia Profile A |

## Contexto

`ReservationsController` repetía `r.StudentId == studentId` en cada acción (`Mine`, `Get`, `Cancel`) y en el conteo de CR-01. Cada copia era correcta y la cubría IT-RES-04. El riesgo estaba en el futuro: una acción nueva podía olvidar el filtro, y con eso un Student vería o cambiaría la reserva de otro. Una omisión así no se nota leyendo una sola acción.

## Decisión

1. **Un solo filtro de propiedad:** `CurrentUser.OwnedBy(this IQueryable<Reservation>, ClaimsPrincipal)` devuelve solo las reservas del Student de la sesión.
   - Vive en `CurrentUser`, el helper que ADR-001 ya permite para la identidad, porque la propiedad es "la identidad aplicada a una consulta". Así no se crea una capa nueva.
   - Toda consulta de `ReservationsController` que devuelve o modifica reservas empieza con `db.Reservations.OwnedBy(User)`.
2. **Excepciones explícitas.** Solo dos casos no pasan por `OwnedBy`:
   - `db.Reservations.Add(...)`: crea, no consulta.
   - El chequeo de disponibilidad del item (BR-RES-001). Mira las reservas de todos en ese item, pero solo devuelve sí o no. Está marcado en el código con el comentario `propiedad: global a propósito`.
3. **Dos pruebas de regresión:**
   - **IT-SEC-10** (HTTP + PostgreSQL real): un Student intenta ver y cancelar la reserva de otro. Todo da 404 `not-found`, la respuesta no revela al dueño ni el Id, la lista propia no la incluye y en la BD no cambia el estado ni aparecen eventos.
   - **UT-ARCH-01**: lee `ReservationsController.cs` y falla si alguna línea consulta `db.Reservations` sin `OwnedBy(User)` y sin ser una de las excepciones. Detecta el olvido en CI, antes del merge.
4. `StaffReservationsController` no cambia: Staff ve todas las reservas (BR-AUT-003) y su frontera es `[Authorize(Roles = Staff)]`.

## Alternativas

| Opción | Por qué no |
|---|---|
| Filtro global de EF Core (`HasQueryFilter`) por usuario | Afecta también a Staff y al seed, y oculta el filtro: para leer la acción hay que saber que existe. Va contra la idea de Profile A |
| Repositorio `IReservationRepository` | Es la capa genérica que CLAUDE.md y Profile A descartan; para 4 consultas no se justifica |
| Dejarlo igual | El riesgo que señaló el profesor queda sin control automático |

## Consecuencias

- **Positivas:** la regla de propiedad está en un lugar, se lee en cada acción y una omisión rompe UT-ARCH-01 en CI.
- **Negativas:** UT-ARCH-01 revisa el texto del código. Si se renombra la variable `db` o se mueve la consulta a otro archivo, hay que ajustar la prueba (falla de forma visible, no silenciosa).

## Historial

| Fecha | Cambio |
|---|---|
| 7 dic 2026 | Aceptado con el feedback del Day 6 (PR #23). |

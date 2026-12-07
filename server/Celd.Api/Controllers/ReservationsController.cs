using Celd.Api.Auth;
using Celd.Api.Contracts;
using Celd.Api.Data;
using Celd.Api.Domain;
using Celd.Api.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Celd.Api.Controllers;

/// <summary>
/// Ventanilla 3: solo Students (FR-RES-001–003, 007).
/// BR-AUT-002: TODA consulta que devuelve o modifica reservas pasa por CurrentUser.OwnedBy(User) (ADR-005).
/// Una reserva ajena se trata como inexistente → 404 (Q-06), sin revelar que existe.
/// Nota: no hay acción DELETE (BR-RES-008).
/// </summary>
[ApiController]
[Route("api/reservations")]
[Authorize(Roles = Roles.Student)]
[ExpireOverdueReservations]   // CR-02: con la regla encendida, una reserva no recogida a tiempo vence antes de la acción
public class ReservationsController(CeldDbContext db, IConfiguration config) : ControllerBase
{
    // UC-002 / FR-RES-001
    [HttpPost]
    public async Task<IActionResult> Create(CreateReservationRequest request, CancellationToken ct)
    {
        var studentId = CurrentUser.Id(User);              // BR-AUT-001: de la cookie, nunca del body

        // ADR-004 / ADR-006: frena la creación masiva automatizada. Contador por usuario en PostgreSQL.
        var lease = await RateLimits.AcquireAsync(db, RateLimits.ReservationsKey(studentId),
            RateLimits.Limit(config, "RateLimiting:ReservationsPerMinute", RateLimits.DefaultReservationsPerMinute), RateLimits.WindowSeconds(config), ct);
        if (!lease.Allowed)
        {
            return RateLimits.Rejected(HttpContext, lease);
        }
        var itemId = request.EquipmentItemId!.Value;

        if (!await db.EquipmentItems.AnyAsync(i => i.Id == itemId, ct))
        {
            return Problems.NotFoundResult("El item no existe.");   // UC-002 E5.1
        }

        // Chequeo previo SOLO para dar un mensaje claro en el caso normal (BR-RES-001).
        // NO es la garantía: dos requests simultáneos pueden pasarlo a la vez.
        // propiedad: global a propósito (UT-ARCH-01). Mira las reservas de TODOS en ese item y solo devuelve sí/no.
        var alreadyActive = await db.Reservations.AnyAsync(
            r => r.EquipmentItemId == itemId
                 && (r.Status == ReservationStatus.Reserved || r.Status == ReservationStatus.CheckedOut), ct);
        if (alreadyActive)
        {
            return Problems.ConflictResult("El item no está disponible.");   // UC-002 E5.2
        }

        // CR-01 (propuesto, APAGADO por defecto): máximo de reservas activas por Student. Con 0 no hay límite y el
        // comportamiento es el del SRS v1.1.1 (BR-RES-001, AC-03). Se activa con Reservations__MaxActivePerStudent
        // solo si el profesor aprueba el CR (docs/week6/03-change-requests.md).
        var maxActive = ReservationPolicies.MaxActivePerStudent(config);
        await using var limitTx = maxActive > 0 ? await db.Database.BeginTransactionAsync(ct) : null;
        if (limitTx is not null)
        {
            // Candado de PostgreSQL por Student hasta el fin de la transacción: dos reservas simultáneas del mismo
            // Student se cuentan una después de la otra y no pueden pasar el límite entre las dos.
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({studentId.ToString()}, 0))", ct);
            var activeCount = await db.Reservations.OwnedBy(User).CountAsync(
                r => r.Status == ReservationStatus.Reserved || r.Status == ReservationStatus.CheckedOut, ct);
            if (activeCount >= maxActive)
            {
                return Problems.ConflictResult(
                    $"Ya tienes {activeCount} reservas activas; el máximo es {maxActive}.",
                    "Cancela o devuelve una antes de reservar otra.");
            }
        }

        var now = DateTime.UtcNow;
        var reservation = new Reservation
        {
            Id = Guid.NewGuid(),
            EquipmentItemId = itemId,
            StudentId = studentId,
            Status = ReservationStatus.Reserved,
            CreatedAtUtc = now,
        };

        // CR-02 (BR-RES-010): con la regla encendida, la reserva guarda hasta cuándo se puede recoger.
        var pickupHours = ReservationPolicies.PickupWindowHours(config);
        if (pickupHours > 0)
        {
            reservation.PickupDeadlineUtc = now.AddHours(pickupHours);
        }

        // BR-RES-004: la reserva y su History Event van en el MISMO SaveChanges (una transacción).
        reservation.History.Add(ReservationTransitions.CreatedEvent(reservation, studentId, now));
        db.Reservations.Add(reservation);

        try
        {
            await db.SaveChangesAsync(ct);
            if (limitTx is not null)
            {
                await limitTx.CommitAsync(ct);
            }
        }
        catch (DbUpdateException ex) when (IsActiveReservationConflict(ex))
        {
            // BR-RES-002 / NFR-REL-001: la base de datos (índice único parcial) escogió otro ganador.
            return Problems.ConflictResult("El item acaba de ser reservado por otra persona.");
        }

        var detail = await db.Reservations.OwnedBy(User).WithDetails().SingleAsync(r => r.Id == reservation.Id, ct);
        return CreatedAtAction(nameof(Get), new { id = reservation.Id }, detail.ToDetail());
    }

    // UC-003 / FR-RES-002
    [HttpGet("mine")]
    public async Task<IActionResult> Mine(CancellationToken ct)
    {
        var list = await db.Reservations.OwnedBy(User).WithDetails()
            .OrderByDescending(r => r.CreatedAtUtc)
            .ToListAsync(ct);
        return Ok(list.Select(r => r.ToSummary()));
    }

    // UC-003 paso 4 / FR-RES-007
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var reservation = await db.Reservations.OwnedBy(User).WithDetails()
            .SingleOrDefaultAsync(r => r.Id == id, ct);
        return reservation is null
            ? Problems.NotFoundResult("La reserva no existe.")      // también si es de otro Student (UC-003 E4.1)
            : Ok(reservation.ToDetail());
    }

    // UC-003 / FR-RES-003
    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        var studentId = CurrentUser.Id(User);
        var reservation = await db.Reservations.OwnedBy(User)
            .SingleOrDefaultAsync(r => r.Id == id, ct);   // BR-AUT-002 (ADR-005)
        if (reservation is null)
        {
            return Problems.NotFoundResult("La reserva no existe.");   // UC-003 E6.1
        }

        // BR-RES-003: la función compartida decide si (estado, acción, rol) es legal y arma el evento.
        var from = reservation.Status;
        var historyEvent = ReservationTransitions.Apply(reservation, ReservationAction.Cancel, CurrentUser.Role(User), studentId, DateTime.UtcNow);
        if (historyEvent is null)
        {
            return Problems.ConflictResult($"No se puede cancelar una reserva en estado {from}.");   // UC-003 E6.2
        }

        db.ReservationHistoryEvents.Add(historyEvent);

        try
        {
            await db.SaveChangesAsync(ct);   // BR-RES-004: estado + evento juntos
        }
        catch (DbUpdateConcurrencyException)
        {
            // BR-RES-006: otra persona cambió la reserva entre la lectura y el guardado (xmin distinto).
            return Problems.ConflictResult("La reserva cambió mientras se procesaba. Vuelve a cargarla.");
        }

        var detail = await db.Reservations.OwnedBy(User).WithDetails().SingleAsync(r => r.Id == id, ct);
        return Ok(detail.ToDetail());
    }

    private static bool IsActiveReservationConflict(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg
        && pg.ConstraintName == CeldDbContext.ActiveReservationIndex;
}

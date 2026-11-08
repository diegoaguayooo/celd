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
/// BR-AUT-002: TODA consulta filtra por StudentId == usuario de la sesión. Una reserva ajena
/// se trata como inexistente → 404 (Q-06), sin revelar que existe.
/// Nota: no hay acción DELETE (BR-RES-008).
/// </summary>
[ApiController]
[Route("api/reservations")]
[Authorize(Roles = Roles.Student)]
public class ReservationsController(CeldDbContext db) : ControllerBase
{
    // UC-002 / FR-RES-001
    [HttpPost]
    public async Task<IActionResult> Create(CreateReservationRequest request, CancellationToken ct)
    {
        var studentId = CurrentUser.Id(User);              // BR-AUT-001: de la cookie, nunca del body
        var itemId = request.EquipmentItemId!.Value;

        if (!await db.EquipmentItems.AnyAsync(i => i.Id == itemId, ct))
        {
            return Problems.NotFoundResult("El item no existe.");   // UC-002 E5.1
        }

        // Chequeo previo SOLO para dar un mensaje claro en el caso normal (BR-RES-001).
        // NO es la garantía: dos requests simultáneos pueden pasarlo a la vez.
        var alreadyActive = await db.Reservations.AnyAsync(
            r => r.EquipmentItemId == itemId
                 && (r.Status == ReservationStatus.Reserved || r.Status == ReservationStatus.CheckedOut), ct);
        if (alreadyActive)
        {
            return Problems.ConflictResult("El item no está disponible.");   // UC-002 E5.2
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

        // BR-RES-004: la reserva y su History Event van en el MISMO SaveChanges (una transacción).
        reservation.History.Add(new ReservationHistoryEvent
        {
            Id = Guid.NewGuid(),
            EventType = ReservationTransitions.CreatedEventType,
            ResultingStatus = ReservationStatus.Reserved,
            ActorUserId = studentId,
            OccurredAtUtc = now,
        });
        db.Reservations.Add(reservation);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsActiveReservationConflict(ex))
        {
            // BR-RES-002 / NFR-REL-001: la base de datos (índice único parcial) escogió otro ganador.
            return Problems.ConflictResult("El item acaba de ser reservado por otra persona.");
        }

        var detail = await db.Reservations.WithDetails().SingleAsync(r => r.Id == reservation.Id, ct);
        return CreatedAtAction(nameof(Get), new { id = reservation.Id }, detail.ToDetail());
    }

    // UC-003 / FR-RES-002
    [HttpGet("mine")]
    public async Task<IActionResult> Mine(CancellationToken ct)
    {
        var studentId = CurrentUser.Id(User);
        var list = await db.Reservations.WithDetails()
            .Where(r => r.StudentId == studentId)
            .OrderByDescending(r => r.CreatedAtUtc)
            .ToListAsync(ct);
        return Ok(list.Select(r => r.ToSummary()));
    }

    // UC-003 paso 4 / FR-RES-007
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var studentId = CurrentUser.Id(User);
        var reservation = await db.Reservations.WithDetails()
            .SingleOrDefaultAsync(r => r.Id == id && r.StudentId == studentId, ct);
        return reservation is null
            ? Problems.NotFoundResult("La reserva no existe.")      // también si es de otro Student (UC-003 E4.1)
            : Ok(reservation.ToDetail());
    }

    // UC-003 / FR-RES-003
    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        var studentId = CurrentUser.Id(User);
        var reservation = await db.Reservations
            .SingleOrDefaultAsync(r => r.Id == id && r.StudentId == studentId, ct);   // BR-AUT-002
        if (reservation is null)
        {
            return Problems.NotFoundResult("La reserva no existe.");   // UC-003 E6.1
        }

        // BR-RES-003: la tabla compartida decide si (estado, acción, rol) es legal.
        if (!ReservationTransitions.TryTransition(reservation.Status, ReservationAction.Cancel, CurrentUser.Role(User), out var to, out var eventType))
        {
            return Problems.ConflictResult($"No se puede cancelar una reserva en estado {reservation.Status}.");   // UC-003 E6.2
        }

        var now = DateTime.UtcNow;
        reservation.Status = to;
        db.ReservationHistoryEvents.Add(new ReservationHistoryEvent
        {
            Id = Guid.NewGuid(),
            ReservationId = reservation.Id,
            EventType = eventType,
            ResultingStatus = to,
            ActorUserId = studentId,
            OccurredAtUtc = now,
        });

        try
        {
            await db.SaveChangesAsync(ct);   // BR-RES-004: estado + evento juntos
        }
        catch (DbUpdateConcurrencyException)
        {
            // BR-RES-006: otra persona cambió la reserva entre la lectura y el guardado (xmin distinto).
            return Problems.ConflictResult("La reserva cambió mientras se procesaba. Vuelve a cargarla.");
        }

        var detail = await db.Reservations.WithDetails().SingleAsync(r => r.Id == id, ct);
        return Ok(detail.ToDetail());
    }

    private static bool IsActiveReservationConflict(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg
        && pg.ConstraintName == CeldDbContext.ActiveReservationIndex;
}

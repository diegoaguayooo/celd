using Celd.Api.Auth;
using Celd.Api.Contracts;
using Celd.Api.Data;
using Celd.Api.Domain;
using Celd.Api.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Celd.Api.Controllers;

/// <summary>
/// Ventanilla 4: solo Staff (FR-RES-004–007). BR-AUT-003: el atributo a nivel de clase es la
/// frontera; los botones del navegador no lo son.
/// </summary>
[ApiController]
[Route("api/staff/reservations")]
[Authorize(Roles = Roles.Staff)]
[ExpireOverdueReservations]   // CR-02: con la regla encendida, una reserva no recogida a tiempo vence antes de la acción
public class StaffReservationsController(CeldDbContext db, IConfiguration config) : ControllerBase
{
    // UC-004 pasos 1–3 / FR-RES-004 (Q-07: todas las reservas, con filtro opcional por estado)
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? status, CancellationToken ct)
    {
        var query = db.Reservations.WithDetails();

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<ReservationStatus>(status, ignoreCase: true, out var parsed))
            {
                return Problems.ValidationResult("Estado desconocido.", "Usa Reserved, CheckedOut, Cancelled o Returned.");
            }

            query = query.Where(r => r.Status == parsed);
        }

        var list = await query.OrderByDescending(r => r.CreatedAtUtc).ToListAsync(ct);
        return Ok(list.Select(r => r.ToSummary()));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var reservation = await db.Reservations.WithDetails().SingleOrDefaultAsync(r => r.Id == id, ct);
        return reservation is null ? Problems.NotFoundResult("La reserva no existe.") : Ok(reservation.ToDetail());
    }

    // UC-004 / FR-RES-005
    [HttpPost("{id:guid}/pickup")]
    public Task<IActionResult> Pickup(Guid id, CancellationToken ct) => Transition(id, ReservationAction.Pickup, ct);

    // UC-005 / FR-RES-006
    [HttpPost("{id:guid}/return")]
    public Task<IActionResult> Return(Guid id, CancellationToken ct) => Transition(id, ReservationAction.Return, ct);

    /// <summary>
    /// Pickup y return. La regla (estado, acción, rol) y el History Event salen de
    /// ReservationTransitions.Apply, la misma función que usa Cancel (H-03 resuelto, ver ADR-001).
    /// </summary>
    private async Task<IActionResult> Transition(Guid id, ReservationAction action, CancellationToken ct)
    {
        var reservation = await db.Reservations.SingleOrDefaultAsync(r => r.Id == id, ct);
        if (reservation is null)
        {
            return Problems.NotFoundResult("La reserva no existe.");
        }

        // BR-RES-003 / BR-RES-006: un return repetido o un pickup sobre una reserva cancelada se rechaza aquí.
        var from = reservation.Status;
        var now = DateTime.UtcNow;
        var historyEvent = ReservationTransitions.Apply(reservation, action, CurrentUser.Role(User), CurrentUser.Id(User), now);
        if (historyEvent is null)
        {
            return Problems.ConflictResult($"La acción {action} no es válida para una reserva en estado {from}.");
        }

        // CR-02 (BR-RES-011): al registrar el pickup se fija la fecha de devolución, en el mismo SaveChanges.
        var loanDays = ReservationPolicies.LoanDays(config);
        if (action == ReservationAction.Pickup && loanDays > 0)
        {
            reservation.DueAtUtc = now.AddDays(loanDays);
        }

        db.ReservationHistoryEvents.Add(historyEvent);

        try
        {
            await db.SaveChangesAsync(ct);   // BR-RES-004: estado + evento en una transacción
        }
        catch (DbUpdateConcurrencyException)
        {
            return Problems.ConflictResult("La reserva cambió mientras se procesaba. Vuelve a cargarla.");
        }

        var detail = await db.Reservations.WithDetails().SingleAsync(r => r.Id == id, ct);
        return Ok(detail.ToDetail());
    }
}

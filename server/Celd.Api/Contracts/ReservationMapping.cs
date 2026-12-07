using Celd.Api.Data;
using Celd.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Celd.Api.Contracts;

/// <summary>
/// Solo lectura y forma de las respuestas (no reglas de negocio). Lo usan los dos controllers
/// de reservas para devolver el estado autoritativo después de cada operación (BR-RES-007).
/// </summary>
public static class ReservationMapping
{
    public static IQueryable<Reservation> WithDetails(this IQueryable<Reservation> query) =>
        query.AsNoTracking()
            .Include(r => r.EquipmentItem)
            .Include(r => r.Student)
            .Include(r => r.History).ThenInclude(h => h.Actor);

    public static ReservationSummary ToSummary(this Reservation r) => new(
        r.Id,
        r.EquipmentItemId,
        r.EquipmentItem!.AssetCode,
        r.EquipmentItem.Name,
        r.Student!.DisplayName,
        r.Status.ToString(),
        ReservationTransitions.IsActive(r.Status),
        r.CreatedAtUtc,
        r.PickupDeadlineUtc,
        r.DueAtUtc,
        ReservationPolicies.IsOverdue(r, DateTime.UtcNow));

    // FR-RES-007: historial cronológico con tipo, hora y actor.
    public static ReservationDetail ToDetail(this Reservation r) => new(
        r.Id,
        r.EquipmentItemId,
        r.EquipmentItem!.AssetCode,
        r.EquipmentItem.Name,
        r.Student!.DisplayName,
        r.Status.ToString(),
        ReservationTransitions.IsActive(r.Status),
        r.CreatedAtUtc,
        r.History
            .OrderBy(h => h.OccurredAtUtc)
            .Select(h => new HistoryEventDto(h.EventType, h.ResultingStatus.ToString(), h.Actor!.DisplayName, h.OccurredAtUtc))
            .ToList(),
        r.PickupDeadlineUtc,
        r.DueAtUtc,
        ReservationPolicies.IsOverdue(r, DateTime.UtcNow));
}

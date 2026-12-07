using Celd.Api.Data;

namespace Celd.Api.Domain;

/// <summary>Estados de una reserva (SRS §3.1). Reserved y CheckedOut son "activos".</summary>
public enum ReservationStatus
{
    Reserved,
    CheckedOut,
    Cancelled,
    Returned,
}

/// <summary>Acciones que intentan cambiar el estado de una reserva existente.</summary>
public enum ReservationAction
{
    Cancel,
    Pickup,
    Return,

    /// <summary>CR-02 (BR-RES-010): la reserva no se recogió a tiempo. Solo la aplica el sistema.</summary>
    Expire,
}

public static class Roles
{
    public const string Student = "Student";
    public const string Staff = "Staff";

    /// <summary>CR-02: actor de las acciones automáticas (vencimiento). No puede iniciar sesión.</summary>
    public const string System = "System";
}

/// <summary>
/// Fuente única de las transiciones legales (BR-RES-003). Helper compartido permitido
/// por ADR-001 §2. Es una función pura: no toca la base de datos ni HTTP, así que se
/// prueba con unit tests (UT-LIFE-01).
///
/// La propiedad de la reserva (BR-AUT-002) NO se valida aquí: la valida la consulta del
/// controller (filtro por StudentId). Aquí solo se valida (estado, acción, rol).
/// </summary>
public static class ReservationTransitions
{
    private static readonly IReadOnlyDictionary<(ReservationStatus From, ReservationAction Action), (ReservationStatus To, string Role, string EventType)> Legal =
        new Dictionary<(ReservationStatus, ReservationAction), (ReservationStatus, string, string)>
        {
            [(ReservationStatus.Reserved, ReservationAction.Pickup)] = (ReservationStatus.CheckedOut, Roles.Staff, "PickedUp"),
            [(ReservationStatus.Reserved, ReservationAction.Cancel)] = (ReservationStatus.Cancelled, Roles.Student, "Cancelled"),
            [(ReservationStatus.CheckedOut, ReservationAction.Return)] = (ReservationStatus.Returned, Roles.Staff, "Returned"),

            // CR-02 (BR-RES-010): 4.ª transición, propuesta al profesor. Solo ocurre si la regla está encendida
            // (Reservations:PickupWindowHours > 0) y solo la aplica el sistema (ReservationPolicies). ADR-007.
            [(ReservationStatus.Reserved, ReservationAction.Expire)] = (ReservationStatus.Cancelled, Roles.System, "Expired"),
        };

    /// <summary>Tipo de evento de historial para la creación (DR-004, Q-13).</summary>
    public const string CreatedEventType = "Created";

    /// <summary>
    /// Devuelve true y el estado destino solo si (from, action, role) es una de las transiciones legales
    /// (las 3 del SRS y la de CR-02). Cualquier otra combinación es ilegal.
    /// </summary>
    public static bool TryTransition(
        ReservationStatus from,
        ReservationAction action,
        string role,
        out ReservationStatus to,
        out string eventType)
    {
        if (Legal.TryGetValue((from, action), out var rule) && rule.Role == role)
        {
            to = rule.To;
            eventType = rule.EventType;
            return true;
        }

        to = from;
        eventType = string.Empty;
        return false;
    }

    public static bool IsActive(ReservationStatus status) =>
        status is ReservationStatus.Reserved or ReservationStatus.CheckedOut;

    /// <summary>
    /// Aplica una transición a una reserva ya cargada: valida (estado, acción, rol), cambia el estado
    /// y devuelve el History Event que la acompaña (BR-RES-003, BR-RES-004, DR-004). Devuelve null si
    /// la transición es ilegal y en ese caso NO toca la reserva.
    ///
    /// Resuelve H-03 (Week 2): antes cada controller repetía "validar → cambiar estado → crear evento".
    /// Sigue siendo una función pura: el controller agrega el evento al DbContext y guarda ambos en un
    /// solo SaveChanges, así la atomicidad la sigue dando la transacción de EF Core.
    /// </summary>
    public static ReservationHistoryEvent? Apply(
        Reservation reservation,
        ReservationAction action,
        string role,
        Guid actorUserId,
        DateTime occurredAtUtc)
    {
        if (!TryTransition(reservation.Status, action, role, out var to, out var eventType))
        {
            return null;
        }

        reservation.Status = to;
        return new ReservationHistoryEvent
        {
            Id = Guid.NewGuid(),
            ReservationId = reservation.Id,
            EventType = eventType,
            ResultingStatus = to,
            ActorUserId = actorUserId,
            OccurredAtUtc = occurredAtUtc,
        };
    }

    /// <summary>Evento de historial de la creación (DR-004, Q-13). Lo usa ReservationsController.Create.</summary>
    public static ReservationHistoryEvent CreatedEvent(Reservation reservation, Guid actorUserId, DateTime occurredAtUtc) => new()
    {
        Id = Guid.NewGuid(),
        ReservationId = reservation.Id,
        EventType = CreatedEventType,
        ResultingStatus = ReservationStatus.Reserved,
        ActorUserId = actorUserId,
        OccurredAtUtc = occurredAtUtc,
    };
}

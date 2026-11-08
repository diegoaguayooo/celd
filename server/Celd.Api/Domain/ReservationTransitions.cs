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
}

public static class Roles
{
    public const string Student = "Student";
    public const string Staff = "Staff";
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
        };

    /// <summary>Tipo de evento de historial para la creación (DR-004, Q-13).</summary>
    public const string CreatedEventType = "Created";

    /// <summary>
    /// Devuelve true y el estado destino solo si (from, action, role) es una de las 3
    /// transiciones legales. Cualquier otra combinación es ilegal.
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
}

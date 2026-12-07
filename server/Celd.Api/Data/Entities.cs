using Celd.Api.Domain;

namespace Celd.Api.Data;

// DR-001
public class EquipmentItem
{
    public Guid Id { get; set; }
    public string AssetCode { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string Description { get; set; } = "";
}

// DR-002. La contraseña se guarda solo como hash (PasswordHasher<T>).
public class User
{
    public Guid Id { get; set; }
    public string UserName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = "";

    /// <summary>Se rota en cada logout; la cookie se valida contra este valor (FR-AUT-002).</summary>
    public string SecurityStamp { get; set; } = Guid.NewGuid().ToString("N");
}

// DR-003
public class Reservation
{
    public Guid Id { get; set; }
    public Guid EquipmentItemId { get; set; }
    public EquipmentItem? EquipmentItem { get; set; }
    public Guid StudentId { get; set; }
    public User? Student { get; set; }
    public ReservationStatus Status { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>CR-02 (BR-RES-010): hasta cuándo se puede recoger. Null si la regla estaba apagada al reservar.</summary>
    public DateTime? PickupDeadlineUtc { get; set; }

    /// <summary>CR-02 (BR-RES-011): fecha de devolución, fijada al registrar el pickup. Null si la regla estaba apagada.</summary>
    public DateTime? DueAtUtc { get; set; }

    /// <summary>
    /// Concurrency token optimista. En PostgreSQL se mapea a la columna de sistema xmin,
    /// que cambia en cada UPDATE (ADR-001 §4).
    /// </summary>
    public uint Version { get; set; }

    public List<ReservationHistoryEvent> History { get; set; } = new();
}

// DR-004
public class ReservationHistoryEvent
{
    public Guid Id { get; set; }
    public Guid ReservationId { get; set; }
    public Reservation? Reservation { get; set; }
    public string EventType { get; set; } = "";
    public ReservationStatus ResultingStatus { get; set; }
    public Guid ActorUserId { get; set; }
    public User? Actor { get; set; }
    public DateTime OccurredAtUtc { get; set; }
}

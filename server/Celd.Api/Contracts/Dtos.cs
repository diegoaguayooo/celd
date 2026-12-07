using System.ComponentModel.DataAnnotations;

namespace Celd.Api.Contracts;

// BR-AUT-001: ningún DTO de entrada tiene studentId, userId ni role.

public record LoginRequest(
    [Required, StringLength(60)] string UserName,
    [Required, StringLength(200)] string Password);

public record MeResponse(Guid Id, string DisplayName, string Role);

public record CsrfResponse(string Token);

public record EquipmentSummary(Guid Id, string AssetCode, string Name, string Category, bool Available);

public record EquipmentDetail(Guid Id, string AssetCode, string Name, string Category, string Description, bool Available);

public record CreateReservationRequest([Required] Guid? EquipmentItemId);

public record HistoryEventDto(string EventType, string ResultingStatus, string ActorDisplayName, DateTime OccurredAtUtc);

public record ReservationSummary(
    Guid Id,
    Guid EquipmentItemId,
    string AssetCode,
    string EquipmentName,
    string StudentDisplayName,
    string Status,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime? PickupDeadlineUtc = null,   // CR-02: hasta cuándo se puede recoger (null si la regla está apagada)
    DateTime? DueAtUtc = null,            // CR-02: fecha de devolución (se fija al registrar el pickup)
    bool IsOverdue = false);              // CR-02: CheckedOut después de su fecha de devolución (calculado)

public record ReservationDetail(
    Guid Id,
    Guid EquipmentItemId,
    string AssetCode,
    string EquipmentName,
    string StudentDisplayName,
    string Status,
    bool IsActive,
    DateTime CreatedAtUtc,
    IReadOnlyList<HistoryEventDto> History,
    DateTime? PickupDeadlineUtc = null,
    DateTime? DueAtUtc = null,
    bool IsOverdue = false);

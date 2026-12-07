using System.Security.Claims;
using Celd.Api.Data;

namespace Celd.Api.Auth;

/// <summary>
/// Helper compartido permitido por ADR-001 §2 (BR-AUT-001): la identidad y el rol salen
/// SOLO de los claims de la cookie validada por el servidor, nunca del body ni de la query.
/// </summary>
public static class CurrentUser
{
    public const string SecurityStampClaim = "celd:stamp";

    /// <summary>ADR-004: momento (Unix, segundos) en que se inició la sesión. No cambia al renovar la cookie.</summary>
    public const string IssuedAtClaim = "celd:issued";

    public static Guid Id(ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(raw, out var id)
            ? id
            : throw new InvalidOperationException("La sesión no tiene un identificador de usuario válido.");
    }

    public static string Role(ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.Role)
        ?? throw new InvalidOperationException("La sesión no tiene rol.");

    public static string DisplayName(ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.Name) ?? "";

    /// <summary>
    /// ADR-005 / BR-AUT-002: las reservas del Student de la sesión, y solo esas. Es el ÚNICO filtro de propiedad:
    /// toda consulta de ReservationsController que devuelve o modifica reservas empieza aquí, en vez de repetir
    /// "r.StudentId == …" en cada acción. Una reserva ajena simplemente no existe para la consulta (→ 404).
    /// La regla la vigilan IT-SEC-10 (matriz de propiedad por HTTP) y UT-ARCH-01 (ninguna consulta la salta).
    /// </summary>
    public static IQueryable<Reservation> OwnedBy(this IQueryable<Reservation> reservations, ClaimsPrincipal user)
    {
        var studentId = Id(user);
        return reservations.Where(r => r.StudentId == studentId);
    }
}

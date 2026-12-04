using System.Security.Claims;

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
}

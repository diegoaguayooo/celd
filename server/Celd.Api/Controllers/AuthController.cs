using System.Security.Claims;
using Celd.Api.Auth;
using Celd.Api.Contracts;
using Celd.Api.Data;
using Celd.Api.Errors;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Celd.Api.Controllers;

/// <summary>Ventanilla 1 (FR-AUT-001–003).</summary>
[ApiController]
[Route("api/auth")]
public class AuthController(CeldDbContext db, IAntiforgery antiforgery) : ControllerBase
{
    /// <summary>
    /// ADR-004 / FR-AUT-001: hash de una contraseña al azar, calculado una vez. Si el usuario no existe se
    /// verifica contra este hash, así la respuesta tarda lo mismo (PBKDF2) que con un usuario real y el
    /// tiempo no revela qué nombres de usuario existen.
    /// </summary>
    private static readonly string TimingDummyHash =
        new PasswordHasher<User>().HashPassword(new User(), Guid.NewGuid().ToString("N"));

    /// <summary>Token CSRF para la SPA. Hay que pedirlo de nuevo después de login y logout.</summary>
    [HttpGet("csrf")]
    [AllowAnonymous]
    public ActionResult<CsrfResponse> Csrf()
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);
        return new CsrfResponse(tokens.RequestToken!);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimits.Login)]   // ADR-004: frena la adivinación de contraseñas por fuerza bruta
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.UserName == request.UserName, ct);

        // FR-AUT-001: mismo mensaje Y mismo trabajo si falla el usuario o la contraseña.
        var hasher = new PasswordHasher<User>();
        bool verified;
        if (user is null)
        {
            _ = hasher.VerifyHashedPassword(new User(), TimingDummyHash, request.Password);   // mismo costo; el resultado no importa
            verified = false;
        }
        else
        {
            verified = hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) != PasswordVerificationResult.Failed;
        }

        if (user is null || !verified)
        {
            return Problems.Result(StatusCodes.Status401Unauthorized, Problems.Unauthenticated, "Usuario o contraseña incorrectos.");
        }

        var identity = new ClaimsIdentity(
            new[]
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.DisplayName),
                new Claim(ClaimTypes.Role, user.Role),
                new Claim(CurrentUser.SecurityStampClaim, user.SecurityStamp),
                new Claim(CurrentUser.IssuedAtClaim, DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture)),
            },
            CookieAuthenticationDefaults.AuthenticationScheme);

        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
        return Ok(new MeResponse(user.Id, user.DisplayName, user.Role));
    }

    /// <summary>FR-AUT-002: borra la cookie Y rota el SecurityStamp, así una copia de la cookie deja de servir.</summary>
    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        var userId = CurrentUser.Id(User);
        var user = await db.Users.SingleAsync(u => u.Id == userId, ct);
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        await db.SaveChangesAsync(ct);

        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }

    /// <summary>FR-AUT-003: rol y nombre para que la SPA arme la navegación (no es frontera de seguridad).</summary>
    [HttpGet("me")]
    [Authorize]
    public ActionResult<MeResponse> Me() =>
        new MeResponse(CurrentUser.Id(User), CurrentUser.DisplayName(User), CurrentUser.Role(User));
}

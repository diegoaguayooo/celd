using Celd.Api.Errors;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Celd.Api.Auth;

/// <summary>
/// NFR-SEC-002: toda petición que cambia estado (POST/PUT/PATCH/DELETE) debe traer el token
/// antiforgery en el header X-CSRF-TOKEN. Se aplica globalmente a todos los controllers.
/// Es infraestructura (como el middleware de errores), no lógica de casos de uso; por eso no
/// contradice "sin capas nuevas" de ADR-001. Devuelve ProblemDetails en vez del 400 vacío
/// que da el filtro estándar de MVC.
/// </summary>
public sealed class RequireAntiforgeryFilter(IAntiforgery antiforgery) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var method = context.HttpContext.Request.Method;
        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method))
        {
            return;
        }

        if (!await antiforgery.IsRequestValidAsync(context.HttpContext))
        {
            context.Result = Problems.Result(
                StatusCodes.Status403Forbidden,
                Problems.Forbidden,
                "Falta el token CSRF o no es válido.");
        }
    }
}

using Microsoft.AspNetCore.Mvc;

namespace Celd.Api.Errors;

/// <summary>
/// Representación de errores consistente (FR-ERR-001): ProblemDetails con un "type" estable
/// por categoría. Nunca incluye detalles internos ni secretos.
/// </summary>
public static class Problems
{
    public const string Validation = "validation";
    public const string Unauthenticated = "unauthenticated";
    public const string Forbidden = "forbidden";
    public const string NotFound = "not-found";
    public const string Conflict = "conflict";
    public const string ServerError = "server-error";

    /// <summary>ADR-004: demasiados intentos en poco tiempo (429). Es una categoría aparte: no es un error de datos.</summary>
    public const string RateLimited = "rate-limited";

    public static ProblemDetails Create(int status, string type, string title, string? detail = null) => new()
    {
        Status = status,
        Type = type,
        Title = title,
        Detail = detail,
    };

    public static ObjectResult Result(int status, string type, string title, string? detail = null) =>
        new(Create(status, type, title, detail))
        {
            StatusCode = status,
            ContentTypes = { "application/problem+json" },
        };

    public static ObjectResult NotFoundResult(string title) => Result(StatusCodes.Status404NotFound, NotFound, title);

    public static ObjectResult ConflictResult(string title, string? detail = null) => Result(StatusCodes.Status409Conflict, Conflict, title, detail);

    public static ObjectResult ValidationResult(string title, string? detail = null) => Result(StatusCodes.Status400BadRequest, Validation, title, detail);

    /// <summary>Escribe un ProblemDetails directamente en la respuesta (para middleware y eventos de cookie auth).</summary>
    public static Task WriteAsync(HttpContext http, int status, string type, string title)
    {
        http.Response.StatusCode = status;
        return http.Response.WriteAsJsonAsync(Create(status, type, title), options: null, contentType: "application/problem+json");
    }
}

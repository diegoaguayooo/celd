using Celd.Api.Contracts;
using Celd.Api.Data;
using Celd.Api.Domain;
using Celd.Api.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Celd.Api.Controllers;

/// <summary>
/// Ventanilla 2: catálogo público (FR-CAT-001–003). No modifica datos, salvo que CR-02 esté encendido: entonces,
/// antes de calcular la disponibilidad, vence las reservas no recogidas a tiempo (ExpireOverdueReservations).
/// </summary>
[ApiController]
[Route("api/equipment")]
[AllowAnonymous]
[ExpireOverdueReservations]
public class EquipmentController(CeldDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? search, [FromQuery] string? category, CancellationToken ct)
    {
        if (search is { Length: > 100 } || category is { Length: > 60 })
        {
            return Problems.ValidationResult("El texto de búsqueda o la categoría son demasiado largos.");
        }

        var query = db.EquipmentItems.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            // FR-CAT-002: búsqueda por nombre sin distinguir mayúsculas. Se escapan los comodines de LIKE.
            var pattern = "%" + EscapeLike(search.Trim()) + "%";
            query = query.Where(i => EF.Functions.ILike(i.Name, pattern, "\\"));
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            var c = category.Trim().ToLower();
            query = query.Where(i => i.Category.ToLower() == c);
        }

        // DR-006: la disponibilidad se CALCULA desde las reservas activas; no hay columna IsAvailable.
        var items = await query
            .OrderBy(i => i.Name)
            .Select(i => new EquipmentSummary(
                i.Id,
                i.AssetCode,
                i.Name,
                i.Category,
                !db.Reservations.Any(r => r.EquipmentItemId == i.Id
                                          && (r.Status == ReservationStatus.Reserved || r.Status == ReservationStatus.CheckedOut))))
            .ToListAsync(ct);

        return Ok(items);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var item = await db.EquipmentItems.AsNoTracking()
            .Where(i => i.Id == id)
            .Select(i => new EquipmentDetail(
                i.Id,
                i.AssetCode,
                i.Name,
                i.Category,
                i.Description,
                !db.Reservations.Any(r => r.EquipmentItemId == i.Id
                                          && (r.Status == ReservationStatus.Reserved || r.Status == ReservationStatus.CheckedOut))))
            .SingleOrDefaultAsync(ct);

        return item is null ? Problems.NotFoundResult("El item no existe.") : Ok(item);
    }

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}

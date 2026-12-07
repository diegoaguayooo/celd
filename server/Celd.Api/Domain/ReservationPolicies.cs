using Celd.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace Celd.Api.Domain;

/// <summary>
/// CR-01 y CR-02 (docs/week6/03-change-requests.md, ADR-007): reglas configurables de reserva. Con su valor por
/// defecto (0) están APAGADAS y el comportamiento es el del SRS v1.1.1. Se encienden con variables de entorno:
///   Reservations__MaxActivePerStudent  (CR-01: cupo de reservas activas por Student)
///   Reservations__PickupWindowHours    (CR-02: horas para recoger; después la reserva vence)
///   Reservations__LoanDays             (CR-02: días de préstamo desde el pickup; después se marca "Atrasado")
/// </summary>
public static class ReservationPolicies
{
    /// <summary>Usuario técnico que firma los vencimientos en el historial (actor "System"). No puede iniciar sesión.</summary>
    public const string SystemUserName = "sistema";

    public static int MaxActivePerStudent(IConfiguration config) => Math.Max(0, config.GetValue("Reservations:MaxActivePerStudent", 0));

    public static int PickupWindowHours(IConfiguration config) => Math.Max(0, config.GetValue("Reservations:PickupWindowHours", 0));

    public static int LoanDays(IConfiguration config) => Math.Max(0, config.GetValue("Reservations:LoanDays", 0));

    /// <summary>CR-02 (BR-RES-011): un préstamo está atrasado si sigue CheckedOut después de su fecha de devolución. Es un dato calculado, no un estado.</summary>
    public static bool IsOverdue(Reservation r, DateTime nowUtc) =>
        r.Status == ReservationStatus.CheckedOut && r.DueAtUtc is { } due && due < nowUtc;

    /// <summary>
    /// CR-02 (BR-RES-010): vence las reservas Reserved cuyo plazo de recogida ya pasó. Se aplica al consultar
    /// (lazy), antes de que la acción lea reservas o disponibilidad: Vercel no tiene procesos en segundo plano.
    /// Cada vencimiento es la transición (Reserved, Expire, System) de ReservationTransitions, con su History
    /// Event en el MISMO SaveChanges (BR-RES-004). Si otra petición ya las venció (xmin), no hace nada.
    /// </summary>
    public static async Task<int> ExpireOverdueAsync(CeldDbContext db, IConfiguration config, CancellationToken ct)
    {
        if (PickupWindowHours(config) == 0)
        {
            return 0;   // regla apagada: comportamiento del SRS v1.1.1
        }

        var now = DateTime.UtcNow;
        var overdue = await db.Reservations
            .Where(r => r.Status == ReservationStatus.Reserved && r.PickupDeadlineUtc != null && r.PickupDeadlineUtc < now)
            .ToListAsync(ct);
        if (overdue.Count == 0)
        {
            return 0;
        }

        var systemId = await db.Users.Where(u => u.UserName == SystemUserName).Select(u => (Guid?)u.Id).SingleOrDefaultAsync(ct);
        if (systemId is null)
        {
            return 0;   // el seed lo crea al arrancar con la regla encendida
        }

        foreach (var reservation in overdue)
        {
            var historyEvent = ReservationTransitions.Apply(reservation, ReservationAction.Expire, Roles.System, systemId.Value, now);
            if (historyEvent is not null)
            {
                db.ReservationHistoryEvents.Add(historyEvent);
            }
        }

        try
        {
            await db.SaveChangesAsync(ct);
            return overdue.Count;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();   // otra petición la venció o la cambió primero; la acción sigue con datos frescos
            return 0;
        }
    }
}

/// <summary>
/// CR-02: aplica los vencimientos antes de la acción. Se pone a nivel de clase en los controllers que leen
/// reservas o disponibilidad, así la regla se ve en el encabezado del controller y vive en un solo lugar.
/// </summary>
public sealed class ExpireOverdueReservationsAttribute() : TypeFilterAttribute(typeof(ExpireOverdueReservationsFilter));

public sealed class ExpireOverdueReservationsFilter(CeldDbContext db, IConfiguration config) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        await ReservationPolicies.ExpireOverdueAsync(db, config, context.HttpContext.RequestAborted);
        await next();
    }
}

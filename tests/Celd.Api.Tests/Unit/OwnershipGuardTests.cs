using System.Text.RegularExpressions;
using Xunit;

namespace Celd.Api.Tests.Unit;

/// <summary>
/// ADR-005: barrera contra regresiones de propiedad (BR-AUT-002). Lee el código de ReservationsController y exige
/// que toda consulta a db.Reservations pase por CurrentUser.OwnedBy(User). Si alguien agrega una acción y olvida
/// el filtro, esta prueba falla en CI antes de que una reserva ajena quede expuesta.
/// Excepciones permitidas: agregar una reserva nueva (db.Reservations.Add) y una consulta marcada con el
/// comentario "propiedad: global a propósito" (el chequeo de disponibilidad, que solo devuelve sí/no).
/// </summary>
public class OwnershipGuardTests
{
    private const string Marker = "propiedad: global a propósito";

    [Fact(DisplayName = "UT-ARCH-01 toda consulta de ReservationsController a db.Reservations pasa por OwnedBy(User) (ADR-005)")]
    public void Every_student_reservation_query_goes_through_the_ownership_filter()
    {
        var path = Path.Combine(RepoRoot(), "server", "Celd.Api", "Controllers", "ReservationsController.cs");
        var lines = File.ReadAllLines(path);

        var offenders = new List<string>();
        var checkedQueries = 0;
        for (var i = 0; i < lines.Length; i++)
        {
            if (!lines[i].Contains("db.Reservations", StringComparison.Ordinal) || lines[i].TrimStart().StartsWith("//", StringComparison.Ordinal))
            {
                continue;
            }

            checkedQueries++;
            var isInsert = lines[i].Contains("db.Reservations.Add(", StringComparison.Ordinal);
            var isOwned = Regex.IsMatch(lines[i], @"db\.Reservations\.OwnedBy\(User\)");
            var isMarkedGlobal = i > 0 && lines[i - 1].Contains(Marker, StringComparison.Ordinal);
            if (!isInsert && !isOwned && !isMarkedGlobal)
            {
                offenders.Add($"línea {i + 1}: {lines[i].Trim()}");
            }
        }

        Assert.True(checkedQueries >= 5, "No se encontraron las consultas esperadas: ¿cambió el archivo?");
        Assert.True(offenders.Count == 0, "Consultas sin OwnedBy(User):\n" + string.Join("\n", offenders));
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Celd.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("No se encontró Celd.sln.");
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Celd.Api.Data;

/// <summary>
/// Solo para `dotnet ef migrations add` (ADR-003). Generar una migración no necesita una base de datos,
/// así que se usa una cadena de conexión sin contraseña que nunca se abre. En ejecución el API usa
/// ConnectionStrings__Celd (Program.cs).
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<CeldDbContext>
{
    public CeldDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<CeldDbContext>();
        CeldDbContext.ConfigureNpgsql(options, "Host=localhost;Database=celd_design_time");
        return new CeldDbContext(options.Options);
    }
}

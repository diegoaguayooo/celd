using Celd.Api.Domain;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Celd.Api.Data;

public class CeldDbContext(DbContextOptions<CeldDbContext> options) : DbContext(options), IDataProtectionKeyContext
{
    /// <summary>Nombre del índice que garantiza BR-RES-002. El controller lo usa para traducir la violación a 409.</summary>
    public const string ActiveReservationIndex = "ux_reservations_one_active_per_item";

    /// <summary>Schema propio de CELD (Supabase expone "public" por su API REST, ADR-002).</summary>
    public const string Schema = "celd";

    /// <summary>
    /// Configuración de Npgsql compartida por el API y por `dotnet ef` (ADR-003): la tabla de migraciones
    /// vive en el mismo schema "celd" que las tablas.
    /// </summary>
    public static void ConfigureNpgsql(DbContextOptionsBuilder options, string connectionString) =>
        options.UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", Schema));

    /// <summary>Cadena tal cual (ConnectionStrings:Celd).</summary>
    public static string ConfiguredConnectionString(IConfiguration config) =>
        config.GetConnectionString("Celd") ?? throw new InvalidOperationException("Falta la configuración ConnectionStrings:Celd.");

    /// <summary>
    /// Conexión del arranque (candado, migraciones, seed): la cadena configurada pero SIN pool de Npgsql, así
    /// la conexión física se cierra al terminar el arranque. Con pool quedaba abierta minutos en cada
    /// instancia y ocupaba uno de los 15 lugares del session pooler de Supabase (H5-10).
    /// </summary>
    public static string StartupConnectionString(IConfiguration config) =>
        new NpgsqlConnectionStringBuilder(ConfiguredConnectionString(config)) { Pooling = false }.ConnectionString;

    /// <summary>
    /// Cadena para las peticiones. Con <c>Database:RuntimePort</c> (en Supabase: 6543, el transaction pooler)
    /// se usa el mismo host y credenciales en ese puerto: el session pooler (5432) admite solo 15 clientes y
    /// varias instancias del API lo agotaban (H5-10). En transaction pooling no se puede reiniciar la sesión
    /// al devolver la conexión (No Reset On Close) y cada instancia limita su pool (Database:MaxPoolSize).
    /// Sin esa configuración (local, CI, pruebas) es la misma cadena.
    /// </summary>
    public static string RuntimeConnectionString(IConfiguration config)
    {
        var cs = ConfiguredConnectionString(config);
        var port = config.GetValue<int?>("Database:RuntimePort");
        if (port is null)
        {
            return cs;
        }

        return new NpgsqlConnectionStringBuilder(cs)
        {
            Port = port.Value,
            NoResetOnClose = true,
            MaxPoolSize = config.GetValue("Database:MaxPoolSize", 10),
        }.ConnectionString;
    }

    public DbSet<EquipmentItem> EquipmentItems => Set<EquipmentItem>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<ReservationHistoryEvent> ReservationHistoryEvents => Set<ReservationHistoryEvent>();

    /// <summary>
    /// Llaves de ASP.NET Core Data Protection (cifran la cookie de sesión y los tokens CSRF). Se guardan
    /// en la BD para que TODAS las instancias del API usen las mismas: con llaves por instancia, una
    /// cookie emitida por una instancia daba 401 en otra (H5-09, visto en Vercel).
    /// </summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        // Supabase expone "public" por su API REST; nuestras tablas viven en "celd" (ADR-002).
        b.HasDefaultSchema(Schema);

        b.Entity<EquipmentItem>(e =>
        {
            e.HasIndex(x => x.AssetCode).IsUnique();
            e.Property(x => x.AssetCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.Property(x => x.Category).HasMaxLength(60).IsRequired();
            e.Property(x => x.Description).HasMaxLength(1000);
        });

        b.Entity<User>(e =>
        {
            e.HasIndex(x => x.UserName).IsUnique();
            e.Property(x => x.UserName).HasMaxLength(60).IsRequired();
            e.Property(x => x.DisplayName).HasMaxLength(120).IsRequired();
            e.Property(x => x.Role).HasMaxLength(20).IsRequired();
            e.Property(x => x.SecurityStamp).HasMaxLength(64).IsRequired();
        });

        b.Entity<Reservation>(e =>
        {
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.HasOne(x => x.EquipmentItem).WithMany().HasForeignKey(x => x.EquipmentItemId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);

            // BR-RES-002 / NFR-REL-001: la garantía real de "una reserva activa por item".
            // Índice único PARCIAL: Cancelled y Returned no cuentan, así el item se puede volver a reservar.
            e.HasIndex(x => x.EquipmentItemId)
                .IsUnique()
                .HasDatabaseName(ActiveReservationIndex)
                .HasFilter("\"Status\" IN ('Reserved', 'CheckedOut')");

            // BR-RES-006: concurrency token optimista mapeado a xmin (Npgsql).
            e.Property(x => x.Version).IsRowVersion();
        });

        b.Entity<ReservationHistoryEvent>(e =>
        {
            e.Property(x => x.ResultingStatus).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.EventType).HasMaxLength(20).IsRequired();
            e.HasOne(x => x.Reservation).WithMany(r => r.History).HasForeignKey(x => x.ReservationId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Actor).WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ReservationId, x.OccurredAtUtc });
        });
    }
}

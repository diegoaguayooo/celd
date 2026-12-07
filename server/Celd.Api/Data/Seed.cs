using Celd.Api.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Celd.Api.Data;

/// <summary>
/// Datos de arranque reproducibles (SRS §2.3): ≥6 items, 2 Students y 1 Staff.
/// Las contraseñas demo NO están en el repo: salen de configuración
/// (variables de entorno Seed__Student1Password, Seed__Student2Password, Seed__StaffPassword).
/// Si falta una, ese usuario no se crea y se registra una advertencia.
/// El SRS pide al menos 2 Students; bruckman es un tercer Student para el profesor, opcional:
/// solo se crea donde exista Seed__BruckmanPassword (en CI y en local no hace falta).
/// Con Seed:ResetPasswords=true, a un usuario demo que ya existe se le pone la contraseña configurada
/// (solo si es distinta) y se rota su SecurityStamp, así sus sesiones abiertas dejan de servir.
/// Sirve para cambiar las contraseñas demo de producción sin tocar la BD a mano (docs/operaciones.md §3).
/// </summary>
public static class Seed
{
    public static readonly (string AssetCode, string Name, string Category, string Description)[] Items =
    {
        ("CAM-01", "Canon EOS R50 Camera", "Camera", "Mirrorless camera with 18-45 mm lens."),
        ("CAM-02", "Sony ZV-E10 Camera", "Camera", "Vlogging camera with kit lens."),
        ("CAM-03", "GoPro HERO12", "Camera", "Action camera with mounts."),
        ("LAP-01", "Dell Latitude 5440 Laptop", "Laptop", "14-inch laptop, 16 GB RAM."),
        ("LAP-02", "MacBook Air M2 Laptop", "Laptop", "13-inch laptop, 8 GB RAM."),
        ("PRJ-01", "Epson Portable Projector", "Projector", "1080p projector with HDMI cable."),
        ("MIC-01", "Rode NT-USB Microphone", "Audio", "USB condenser microphone."),
        ("TRI-01", "Manfrotto Tripod", "Accessory", "Aluminium tripod, 160 cm."),
    };

    public static readonly (string UserName, string DisplayName, string Role, string Key)[] Users =
    {
        ("student1", "Student One", Roles.Student, "Seed:Student1Password"),
        ("student2", "Student Two", Roles.Student, "Seed:Student2Password"),
        ("staff1", "Desk Staff", Roles.Staff, "Seed:StaffPassword"),
        ("bruckman", "Bruckman", Roles.Student, "Seed:BruckmanPassword"),
    };

    /// <summary>ADR-004: largo mínimo de una contraseña demo configurada (las de producción tienen 25 o más).</summary>
    public const int MinPasswordLength = 12;

    /// <summary>Claves de contraseña configuradas (no vacías) más cortas que el mínimo. Program.cs no arranca en producción si hay alguna.</summary>
    public static IReadOnlyList<string> WeakPasswordKeys(IConfiguration config) =>
        Users.Select(u => u.Key)
            .Where(k => !string.IsNullOrEmpty(config[k]) && config[k]!.Length < MinPasswordLength)
            .ToList();

    public static async Task RunAsync(CeldDbContext db, IConfiguration config, ILogger logger, CancellationToken ct = default)
    {
        if (!await db.EquipmentItems.AnyAsync(ct))
        {
            foreach (var (code, name, category, description) in Items)
            {
                db.EquipmentItems.Add(new EquipmentItem
                {
                    Id = Guid.NewGuid(),
                    AssetCode = code,
                    Name = name,
                    Category = category,
                    Description = description,
                });
            }
        }

        var hasher = new PasswordHasher<User>();
        var users = Users;

        var resetPasswords = config.GetValue("Seed:ResetPasswords", false);
        foreach (var u in users)
        {
            var password = config[u.Key];
            var existing = await db.Users.SingleOrDefaultAsync(x => x.UserName == u.UserName, ct);
            if (existing is not null)
            {
                if (resetPasswords && !string.IsNullOrWhiteSpace(password)
                    && hasher.VerifyHashedPassword(existing, existing.PasswordHash, password) == PasswordVerificationResult.Failed)
                {
                    existing.PasswordHash = hasher.HashPassword(existing, password);
                    existing.SecurityStamp = Guid.NewGuid().ToString("N");
                    logger.LogWarning("Seed: se cambió la contraseña de {UserName} (Seed:ResetPasswords) y se cerraron sus sesiones.", u.UserName);
                }

                continue;
            }

            if (string.IsNullOrWhiteSpace(password))
            {
                logger.LogWarning("Seed: no se creó {UserName} porque falta la configuración {Key}.", u.UserName, u.Key);
                continue;
            }

            var user = new User
            {
                Id = Guid.NewGuid(),
                UserName = u.UserName,
                DisplayName = u.DisplayName,
                Role = u.Role,
                SecurityStamp = Guid.NewGuid().ToString("N"),
            };
            user.PasswordHash = hasher.HashPassword(user, password);
            db.Users.Add(user);
        }

        // CR-02: con la regla de vencimiento encendida, existe el usuario técnico que firma los vencimientos en el
        // historial (actor System). Su contraseña es aleatoria y no se guarda en ningún lado, y el login lo rechaza
        // por su rol: nadie puede entrar con él.
        if (ReservationPolicies.PickupWindowHours(config) > 0
            && !await db.Users.AnyAsync(u => u.UserName == ReservationPolicies.SystemUserName, ct))
        {
            var system = new User
            {
                Id = Guid.NewGuid(),
                UserName = ReservationPolicies.SystemUserName,
                DisplayName = "Sistema (vencimiento automático)",
                Role = Roles.System,
                SecurityStamp = Guid.NewGuid().ToString("N"),
            };
            system.PasswordHash = hasher.HashPassword(system, Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"));
            db.Users.Add(system);
            logger.LogInformation("Seed: se creó el usuario técnico {UserName} para los vencimientos de CR-02.", ReservationPolicies.SystemUserName);
        }

        await db.SaveChangesAsync(ct);
    }
}

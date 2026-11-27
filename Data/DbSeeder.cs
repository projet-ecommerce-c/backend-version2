using Ecommerce.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Api.Data;

public static class DbSeeder
{
    /// <summary>
    /// Crée le premier administrateur s'il n'en existe aucun.
    /// Identifiants lus dans la configuration (user-secrets) : SeedAdmin:Email / SeedAdmin:Password.
    /// </summary>
    public static async Task SeedAdminAsync(AppDbContext db, IConfiguration config, ILogger logger)
    {
        if (await db.Administrateurs.AnyAsync()) return;

        var email = config["SeedAdmin:Email"];
        var password = config["SeedAdmin:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Aucun administrateur en base et SeedAdmin:Email / SeedAdmin:Password non configurés.");
            return;
        }

        db.Administrateurs.Add(new Administrateur
        {
            Nom = config["SeedAdmin:Nom"] ?? "Admin",
            Prenom = config["SeedAdmin:Prenom"] ?? "Principal",
            Email = email.Trim().ToLowerInvariant(),
            MotDePasseHash = BCrypt.Net.BCrypt.HashPassword(password)
        });
        await db.SaveChangesAsync();
        logger.LogInformation("Administrateur initial créé : {Email}", email);
    }
}

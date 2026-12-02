using Ecommerce.Api.Data;
using Ecommerce.Api.Dtos;
using Ecommerce.Api.Models;
using Ecommerce.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Api.Controllers.Admin;

[ApiController]
[Route("api/admin/auth")]
public class AuthController(AppDbContext db, JwtService jwt) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest req)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var admin = await db.Administrateurs.FirstOrDefaultAsync(a => a.Email.ToLower() == email);

        if (admin is null || !BCrypt.Net.BCrypt.Verify(req.Password, admin.MotDePasseHash))
            return Problem(title: "Email ou mot de passe incorrect.", statusCode: StatusCodes.Status401Unauthorized);

        return Ok(new AuthResponse(jwt.GenerateToken(admin, "Admin"), ToDto(admin)));
    }
    
    [HttpPost("register")]
[AllowAnonymous]
public async Task<IActionResult> Register(RegisterAdminRequest req)
{
    var email = req.Email.Trim().ToLowerInvariant();

    // Vérifier si l'email existe déjà
    var exists = await db.Utilisateurs
        .AnyAsync(u => u.Email.ToLower() == email);

    if (exists)
        return Conflict(new { message = "Cet email existe déjà." });

    // Créer le nouvel administrateur
    var admin = new Administrateur
    {
        Nom = req.Nom.Trim(),
        Prenom = req.Prenom.Trim(),
        Email = email,
        Telephone = req.Telephone?.Trim(),
        MotDePasseHash = BCrypt.Net.BCrypt.HashPassword(req.Password)
    };

    db.Administrateurs.Add(admin);

    await db.SaveChangesAsync();

    return Ok(new
    {
        message = "Administrateur créé avec succès.",
        id = admin.Id,
        email = admin.Email
    });
}
    [HttpGet("me")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<AdminProfilDto>> Me()
    {
        var admin = await db.Administrateurs.AsNoTracking().FirstOrDefaultAsync(a => a.Id == User.GetUserId());
        return admin is null ? NotFound() : Ok(ToDto(admin));
    }

    [HttpPut("me")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<AdminProfilDto>> UpdateProfil(UpdateProfilRequest req)
    {
        var admin = await db.Administrateurs.FirstOrDefaultAsync(a => a.Id == User.GetUserId());
        if (admin is null) return NotFound();

        admin.Nom = req.Nom.Trim();
        admin.Prenom = req.Prenom.Trim();
        admin.Telephone = req.Telephone?.Trim();
        await db.SaveChangesAsync();
        return Ok(ToDto(admin));
    }

    [HttpPut("me/mot-de-passe")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest req)
    {
        var admin = await db.Administrateurs.FirstOrDefaultAsync(a => a.Id == User.GetUserId());
        if (admin is null) return NotFound();

        if (!BCrypt.Net.BCrypt.Verify(req.AncienMotDePasse, admin.MotDePasseHash))
            return Problem(title: "Ancien mot de passe incorrect.", statusCode: StatusCodes.Status400BadRequest);

        admin.MotDePasseHash = BCrypt.Net.BCrypt.HashPassword(req.NouveauMotDePasse);
        await db.SaveChangesAsync();
        return NoContent();
    }

    private static AdminProfilDto ToDto(Administrateur a) => new(a.Id, a.Nom, a.Prenom, a.Email, a.Telephone);
}

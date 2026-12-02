using Ecommerce.Api.Data;
using Ecommerce.Api.Dtos;
using Ecommerce.Api.Dtos.EspaceClient;
using Ecommerce.Api.Models;
using Ecommerce.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Api.Controllers.EspaceClient;

/// <summary>
/// Inscription, connexion et profil du client.
/// La déconnexion se fait côté frontend en supprimant le token (JWT sans état).
/// </summary>
[ApiController]
[Route("api/auth")]
public class ClientAuthController(AppDbContext db, JwtService jwt) : ControllerBase
{
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<ActionResult<ClientAuthResponse>> Register(InscriptionRequest req)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        if (await db.Utilisateurs.AnyAsync(u => u.Email.ToLower() == email))
            return Problem(title: "Un compte existe déjà avec cet email.", statusCode: StatusCodes.Status409Conflict);

        var client = new Client
        {
            Nom = req.Nom.Trim(),
            Prenom = req.Prenom.Trim(),
            Email = email,
            Telephone = req.Telephone?.Trim(),
            MotDePasseHash = BCrypt.Net.BCrypt.HashPassword(req.Password),
            EstActif = true
        };
        if (req.Adresse is not null)
        {
            client.Adresses.Add(new Adresse
            {
                Rue = req.Adresse.Rue.Trim(),
                NumeroMaison = req.Adresse.NumeroMaison.Trim(),
                CodePostal = req.Adresse.CodePostal.Trim(),
                Ville = req.Adresse.Ville.Trim(),
                Pays = req.Adresse.Pays.Trim()
            });
        }

        db.Clients.Add(client);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return Problem(title: "Un compte existe déjà avec cet email.", statusCode: StatusCodes.Status409Conflict);
        }

        return Created("/api/auth/me", new ClientAuthResponse(jwt.GenerateToken(client, "Client"), ToDto(client)));
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<ClientAuthResponse>> Login(LoginRequest req)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var client = await db.Clients.FirstOrDefaultAsync(c => c.Email.ToLower() == email);

        if (client is null || !BCrypt.Net.BCrypt.Verify(req.Password, client.MotDePasseHash))
            return Problem(title: "Email ou mot de passe incorrect.", statusCode: StatusCodes.Status401Unauthorized);

        if (!client.EstActif)
            return Problem(title: "Votre compte est désactivé. Contactez le support.", statusCode: StatusCodes.Status403Forbidden);

        return Ok(new ClientAuthResponse(jwt.GenerateToken(client, "Client"), ToDto(client)));
    }

    [HttpGet("me")]
    [Authorize(Roles = "Client")]
    [ClientActif]
    public async Task<ActionResult<MonProfilDto>> Me()
    {
        var client = await db.Clients.AsNoTracking().FirstOrDefaultAsync(c => c.Id == User.GetUserId());
        return client is null ? NotFound() : Ok(ToDto(client));
    }

    [HttpPut("me")]
    [Authorize(Roles = "Client")]
    [ClientActif]
    public async Task<ActionResult<MonProfilDto>> UpdateProfil(UpdateProfilRequest req)
    {
        var client = await db.Clients.FirstOrDefaultAsync(c => c.Id == User.GetUserId());
        if (client is null) return NotFound();

        client.Nom = req.Nom.Trim();
        client.Prenom = req.Prenom.Trim();
        client.Telephone = req.Telephone?.Trim();
        await db.SaveChangesAsync();
        return Ok(ToDto(client));
    }

    [HttpPut("me/mot-de-passe")]
    [Authorize(Roles = "Client")]
    [ClientActif]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest req)
    {
        var client = await db.Clients.FirstOrDefaultAsync(c => c.Id == User.GetUserId());
        if (client is null) return NotFound();

        if (!BCrypt.Net.BCrypt.Verify(req.AncienMotDePasse, client.MotDePasseHash))
            return Problem(title: "Ancien mot de passe incorrect.", statusCode: StatusCodes.Status400BadRequest);

        client.MotDePasseHash = BCrypt.Net.BCrypt.HashPassword(req.NouveauMotDePasse);
        await db.SaveChangesAsync();
        return NoContent();
    }

    private static MonProfilDto ToDto(Client c) => new(c.Id, c.Nom, c.Prenom, c.Email, c.Telephone);
}

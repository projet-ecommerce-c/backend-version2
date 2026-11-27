using Ecommerce.Api.Data;
using Ecommerce.Api.Dtos;
using Ecommerce.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Api.Controllers.Admin;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/clients")]
public class ClientsController(AppDbContext db) : ControllerBase
{
    private static readonly StatutCommande[] StatutsComptabilises =
        [StatutCommande.Confirmee, StatutCommande.EnPreparation, StatutCommande.Livree];

    /// <summary>Liste paginée. Recherche : nom, prénom, email. Tri : nom | email.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<ClientListItemDto>>> GetAll(
        [FromQuery] string? search, [FromQuery] bool? estActif,
        [FromQuery] string sortBy = "nom", [FromQuery] bool desc = false,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 10)
    {
        var query = db.Clients.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var p = $"%{search.Trim()}%";
            query = query.Where(c =>
                EF.Functions.ILike(c.Nom, p) || EF.Functions.ILike(c.Prenom, p) || EF.Functions.ILike(c.Email, p));
        }
        if (estActif.HasValue) query = query.Where(c => c.EstActif == estActif.Value);

        query = (sortBy.ToLowerInvariant(), desc) switch
        {
            ("email", false) => query.OrderBy(c => c.Email),
            ("email", true) => query.OrderByDescending(c => c.Email),
            (_, true) => query.OrderByDescending(c => c.Nom).ThenByDescending(c => c.Prenom),
            _ => query.OrderBy(c => c.Nom).ThenBy(c => c.Prenom)
        };

        var result = await query.Select(c => new ClientListItemDto(
                c.Id, c.Nom, c.Prenom, c.Email, c.Telephone, c.EstActif,
                c.Commandes.Count(o => o.Statut != StatutCommande.EnAttente || o.Paiement != null)))
            .ToPagedAsync(page, pageSize);

        return Ok(result);
    }

    /// <summary>Profil d'un client : infos, adresses, nombre de commandes, total dépensé.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ClientDetailDto>> GetById(int id)
    {
        var client = await db.Clients.AsNoTracking().Include(c => c.Adresses).FirstOrDefaultAsync(c => c.Id == id);
        if (client is null) return NotFound();

        var nbCommandes = await db.Commandes.CountAsync(c =>
            c.ClientId == id && (c.Statut != StatutCommande.EnAttente || c.Paiement != null));
        var total = await db.Commandes
            .Where(c => c.ClientId == id && StatutsComptabilises.Contains(c.Statut))
            .SumAsync(c => (decimal?)c.MontantTotal) ?? 0m;

        var adresses = client.Adresses
            .Select(a => new AdresseDto(a.Id, a.Rue, a.NumeroMaison, a.CodePostal, a.Ville, a.Pays))
            .ToList();

        return Ok(new ClientDetailDto(
            client.Id, client.Nom, client.Prenom, client.Email, client.Telephone, client.EstActif,
            adresses, nbCommandes, total));
    }

    [HttpPut("{id:int}/activer")]
    public Task<IActionResult> Activer(int id) => SetActif(id, true);

    [HttpPut("{id:int}/desactiver")]
    public Task<IActionResult> Desactiver(int id) => SetActif(id, false);

    private async Task<IActionResult> SetActif(int id, bool actif)
    {
        var client = await db.Clients.FirstOrDefaultAsync(c => c.Id == id);
        if (client is null) return NotFound();

        client.EstActif = actif;
        await db.SaveChangesAsync();
        return NoContent();
    }
}

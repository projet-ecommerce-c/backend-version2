using System.Globalization;
using Ecommerce.Api.Data;
using Ecommerce.Api.Dtos;
using Ecommerce.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Api.Controllers.Admin;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/dashboard")]
public class DashboardController(AppDbContext db) : ControllerBase
{
    // Chiffre d'affaires = commandes confirmées, en préparation ou livrées (ni en attente, ni annulées)
    private static readonly StatutCommande[] StatutsVente =
        [StatutCommande.Confirmee, StatutCommande.EnPreparation, StatutCommande.Livree];

    /// <summary>Indicateurs globaux : clients, commandes, CA, stocks.</summary>
    [HttpGet]
    public async Task<ActionResult<DashboardResumeDto>> Resume()
    {
        var nbClients = await db.Clients.CountAsync();
        var nbCommandes = await db.Commandes.CountAsync(c => c.Statut != StatutCommande.EnAttente || c.Paiement != null);
        var aConfirmer = await db.Commandes.CountAsync(c => c.Statut == StatutCommande.EnAttente && c.Paiement != null);
        var ca = await db.Commandes.Where(c => StatutsVente.Contains(c.Statut))
            .SumAsync(c => (decimal?)c.MontantTotal) ?? 0m;
        var disponibles = await db.Produits.CountAsync(p => p.QuantiteDisponible > 0);
        var rupture = await db.Produits.CountAsync(p => p.QuantiteDisponible == 0);

        return Ok(new DashboardResumeDto(nbClients, nbCommandes, aConfirmer, ca, disponibles, rupture));
    }

    /// <summary>Ventes par période (groupBy : jour | mois). Par défaut : 30 derniers jours.</summary>
    [HttpGet("ventes")]
    public async Task<ActionResult<IReadOnlyList<VenteParPeriodeDto>>> Ventes(
        [FromQuery] DateTime? debut, [FromQuery] DateTime? fin, [FromQuery] string groupBy = "jour")
    {
        var d = DateTime.SpecifyKind((debut ?? DateTime.UtcNow.AddDays(-30)).Date, DateTimeKind.Utc);
        var f = DateTime.SpecifyKind((fin ?? DateTime.UtcNow).Date, DateTimeKind.Utc).AddDays(1);

        var rows = await db.Commandes.AsNoTracking()
            .Where(c => StatutsVente.Contains(c.Statut) && c.DateCommande >= d && c.DateCommande < f)
            .Select(c => new { c.DateCommande, c.MontantTotal })
            .ToListAsync();

        var parMois = groupBy.Equals("mois", StringComparison.OrdinalIgnoreCase);
        var format = parMois ? "yyyy-MM" : "yyyy-MM-dd";

        var result = rows
            .GroupBy(r => r.DateCommande.ToString(format, CultureInfo.InvariantCulture))
            .OrderBy(g => g.Key)
            .Select(g => new VenteParPeriodeDto(g.Key, g.Count(), g.Sum(x => x.MontantTotal)))
            .ToList();

        return Ok(result);
    }

    /// <summary>Produits les plus vendus (par quantité).</summary>
    /// <summary>Produits les plus vendus (par quantité).</summary>
[HttpGet("top-produits")]
public async Task<ActionResult<IReadOnlyList<TopProduitDto>>> TopProduits(
    [FromQuery] int limit = 5)
{
    limit = Math.Clamp(limit, 1, 50);

    var rows = await db.LignesCommande
        .AsNoTracking()
        .Where(l => StatutsVente.Contains(l.Commande.Statut))
        .GroupBy(l => l.ProduitId)
        .Select(g => new
        {
            ProduitId = g.Key,
            QuantiteVendue = g.Sum(l => l.Quantite),
            ChiffreAffaires = g.Sum(l => (decimal)l.Quantite * l.PrixUnitaire)
        })
        .OrderByDescending(x => x.QuantiteVendue)
        .Take(limit)
        .ToListAsync();

    var ids = rows.Select(x => x.ProduitId).ToList();

    var noms = await db.Produits
        .AsNoTracking()
        .Where(p => ids.Contains(p.Id))
        .Select(p => new
        {
            p.Id,
            p.Nom
        })
        .ToDictionaryAsync(p => p.Id, p => p.Nom);

    var top = rows.Select(x => new TopProduitDto(
        x.ProduitId,
        noms.GetValueOrDefault(x.ProduitId, "Produit supprimé"),
        x.QuantiteVendue,
        x.ChiffreAffaires
    )).ToList();

    return Ok(top);
}
    /// <summary>Stocks : produits disponibles / en rupture + liste des stocks faibles (seuil configurable).</summary>
    [HttpGet("stocks")]
    public async Task<ActionResult<StocksDto>> Stocks([FromQuery] int seuil = 5)
    {
        var disponibles = await db.Produits.CountAsync(p => p.QuantiteDisponible > 0);

        var enRupture = await db.Produits.AsNoTracking()
            .Where(p => p.QuantiteDisponible == 0)
            .OrderBy(p => p.Nom)
            .Select(p => new StockProduitDto(p.Id, p.Nom, p.QuantiteDisponible))
            .ToListAsync();

        var faible = await db.Produits.AsNoTracking()
            .Where(p => p.QuantiteDisponible > 0 && p.QuantiteDisponible <= seuil)
            .OrderBy(p => p.QuantiteDisponible)
            .Select(p => new StockProduitDto(p.Id, p.Nom, p.QuantiteDisponible))
            .ToListAsync();

        return Ok(new StocksDto(disponibles, enRupture.Count, enRupture, faible));
    }
}

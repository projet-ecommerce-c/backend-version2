using Ecommerce.Api.Data;
using Ecommerce.Api.Dtos.EspaceClient;
using Ecommerce.Api.Models;
using Ecommerce.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Api.Controllers.EspaceClient;

/// <summary>
/// Panier = commande au statut EnAttente SANS paiement (une seule par client).
/// Le total est recalculé automatiquement à chaque modification.
/// </summary>
[ApiController]
[Authorize(Roles = "Client")]
[ClientActif]
[Route("api/client/panier")]
public class PanierController(AppDbContext db) : ControllerBase
{
    private int ClientId => User.GetUserId();

    [HttpGet]
    public async Task<ActionResult<PanierDto>> Get()
    {
        var panier = await GetPanierAsync();
        if (panier is not null)
        {
            Synchroniser(panier);
            await db.SaveChangesAsync();
        }
        return Ok(ToDto(panier));
    }

    /// <summary>Ajouter un produit (si déjà présent, la quantité est cumulée).</summary>
    [HttpPost("lignes")]
    public async Task<ActionResult<PanierDto>> Ajouter(AjoutPanierRequest req)
    {
        var produit = await db.Produits.FirstOrDefaultAsync(p => p.Id == req.ProduitId);
        if (produit is null)
            return Problem(title: "Produit introuvable.", statusCode: StatusCodes.Status404NotFound);

        if (produit.QuantiteDisponible <= 0)
            return Problem(title: $"« {produit.Nom} » est en rupture de stock et ne peut pas être commandé.",
                statusCode: StatusCodes.Status409Conflict);

        var panier = await GetPanierAsync() ?? CreerPanier();
        var ligne = panier.Lignes.FirstOrDefault(l => l.ProduitId == produit.Id);
        var nouvelleQuantite = (ligne?.Quantite ?? 0) + req.Quantite;

        if (nouvelleQuantite > produit.QuantiteDisponible)
            return Problem(title: $"Stock insuffisant : {produit.QuantiteDisponible} unité(s) disponible(s) pour « {produit.Nom} ».",
                statusCode: StatusCodes.Status409Conflict);

        if (ligne is null)
        {
            ligne = new LigneCommande { ProduitId = produit.Id, Produit = produit };
            panier.Lignes.Add(ligne);
        }
        ligne.Quantite = nouvelleQuantite;

        Synchroniser(panier);
        await db.SaveChangesAsync();
        return Ok(ToDto(panier));
    }

    /// <summary>Augmenter ou diminuer : fixe la nouvelle quantité d'une ligne.</summary>
    [HttpPut("lignes/{produitId:int}")]
    public async Task<ActionResult<PanierDto>> ModifierQuantite(int produitId, ModifierQuantiteRequest req)
    {
        var panier = await GetPanierAsync();
        var ligne = panier?.Lignes.FirstOrDefault(l => l.ProduitId == produitId);
        if (panier is null || ligne is null)
            return Problem(title: "Ce produit n'est pas dans votre panier.", statusCode: StatusCodes.Status404NotFound);

        if (req.Quantite > ligne.Produit.QuantiteDisponible)
            return Problem(title: $"Stock insuffisant : {ligne.Produit.QuantiteDisponible} unité(s) disponible(s) pour « {ligne.Produit.Nom} ».",
                statusCode: StatusCodes.Status409Conflict);

        ligne.Quantite = req.Quantite;
        Synchroniser(panier);
        await db.SaveChangesAsync();
        return Ok(ToDto(panier));
    }

    [HttpDelete("lignes/{produitId:int}")]
    public async Task<ActionResult<PanierDto>> SupprimerLigne(int produitId)
    {
        var panier = await GetPanierAsync();
        var ligne = panier?.Lignes.FirstOrDefault(l => l.ProduitId == produitId);
        if (panier is null || ligne is null)
            return Problem(title: "Ce produit n'est pas dans votre panier.", statusCode: StatusCodes.Status404NotFound);

        panier.Lignes.Remove(ligne);
        db.LignesCommande.Remove(ligne);
        Synchroniser(panier);
        await db.SaveChangesAsync();
        return Ok(ToDto(panier));
    }

    /// <summary>Vider complètement le panier.</summary>
    [HttpDelete]
    public async Task<IActionResult> Vider()
    {
        var panier = await GetPanierAsync();
        if (panier is not null)
        {
            db.Commandes.Remove(panier);
            await db.SaveChangesAsync();
        }
        return NoContent();
    }

    /// <summary>
    /// Valider le panier : vérifie qu'il n'est pas vide et que le stock suffit,
    /// remet les prix à jour. Ne crée pas la commande (voir POST api/client/commandes/confirmer).
    /// </summary>
    [HttpPost("valider")]
    public async Task<ActionResult<ValidationPanierDto>> Valider()
    {
        var panier = await GetPanierAsync();
        var problemes = new List<string>();

        if (panier is null || panier.Lignes.Count == 0)
        {
            problemes.Add("Le panier est vide.");
        }
        else
        {
            foreach (var l in panier.Lignes)
            {
                var stock = l.Produit.QuantiteDisponible;
                if (stock <= 0)
                    problemes.Add($"« {l.Produit.Nom} » est en rupture de stock : retirez-le du panier.");
                else if (l.Quantite > stock)
                    problemes.Add($"« {l.Produit.Nom} » : {stock} disponible(s), {l.Quantite} demandé(s).");
            }
            Synchroniser(panier);
            await db.SaveChangesAsync();
        }

        return Ok(new ValidationPanierDto(problemes.Count == 0, problemes, ToDto(panier)));
    }

    // ---------- helpers ----------

    private Task<Commande?> GetPanierAsync() => db.Commandes
        .Include(c => c.Lignes).ThenInclude(l => l.Produit)
        .FirstOrDefaultAsync(c => c.ClientId == ClientId && c.Statut == StatutCommande.EnAttente && c.Paiement == null);

    private Commande CreerPanier()
    {
        var panier = new Commande
        {
            ClientId = ClientId,
            Reference = ReferenceGenerator.Panier(),
            Statut = StatutCommande.EnAttente,
            DateCommande = DateTime.UtcNow
        };
        db.Commandes.Add(panier);
        return panier;
    }

    /// <summary>Applique les prix actuels des produits et recalcule le total.</summary>
    private static void Synchroniser(Commande panier)
    {
        foreach (var l in panier.Lignes) l.PrixUnitaire = l.Produit.Prix;
        panier.MontantTotal = panier.Lignes.Sum(l => l.Quantite * l.PrixUnitaire);
    }

    private static PanierDto ToDto(Commande? panier)
    {
        if (panier is null) return new PanierDto(null, new List<LignePanierDto>(), 0, 0m);

        var lignes = panier.Lignes.OrderBy(l => l.ProduitId)
            .Select(l => new LignePanierDto(
                l.ProduitId, l.Produit.Nom, l.Produit.Image, l.Quantite, l.PrixUnitaire,
                l.Quantite * l.PrixUnitaire, l.Produit.QuantiteDisponible))
            .ToList();

        return new PanierDto(panier.Id == 0 ? null : panier.Id, lignes, lignes.Sum(l => l.Quantite), lignes.Sum(l => l.SousTotal));
    }
}

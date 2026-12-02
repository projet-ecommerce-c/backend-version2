using Ecommerce.Api.Data;
using Ecommerce.Api.Dtos;
using Ecommerce.Api.Dtos.EspaceClient;
using Ecommerce.Api.Models;
using Ecommerce.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Api.Controllers.EspaceClient;

/// <summary>Confirmation de commande, paiement et suivi côté client.</summary>
[ApiController]
[Authorize(Roles = "Client")]
[ClientActif]
[Route("api/client/commandes")]
public class CommandesClientController(AppDbContext db) : ControllerBase
{
    private static readonly StatutCommande[] OrdreSuivi =
        [StatutCommande.EnAttente, StatutCommande.Confirmee, StatutCommande.EnPreparation, StatutCommande.Livree];

    /// <summary>Mes commandes (hors panier). Filtres : statut, dateDebut, dateFin. Tri : date | montant.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<MaCommandeListItemDto>>> GetAll(
        [FromQuery] StatutCommande? statut, [FromQuery] DateTime? dateDebut, [FromQuery] DateTime? dateFin,
        [FromQuery] string sortBy = "date", [FromQuery] bool desc = true,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 10)
    {
        var uid = User.GetUserId();
        var query = db.Commandes.AsNoTracking()
            .Where(c => c.ClientId == uid && (c.Statut != StatutCommande.EnAttente || c.Paiement != null));

        if (statut.HasValue) query = query.Where(c => c.Statut == statut.Value);
        if (dateDebut.HasValue)
        {
            var d = DateTime.SpecifyKind(dateDebut.Value.Date, DateTimeKind.Utc);
            query = query.Where(c => c.DateCommande >= d);
        }
        if (dateFin.HasValue)
        {
            var f = DateTime.SpecifyKind(dateFin.Value.Date, DateTimeKind.Utc).AddDays(1);
            query = query.Where(c => c.DateCommande < f);
        }

        query = (sortBy.ToLowerInvariant(), desc) switch
        {
            ("montant", false) => query.OrderBy(c => c.MontantTotal),
            ("montant", true) => query.OrderByDescending(c => c.MontantTotal),
            (_, false) => query.OrderBy(c => c.DateCommande),
            _ => query.OrderByDescending(c => c.DateCommande)
        };

        var result = await query.Select(c => new MaCommandeListItemDto(
                c.Id, c.Reference, c.DateCommande, c.Statut, c.MontantTotal,
                c.Lignes.Sum(l => l.Quantite),
                c.Paiement != null ? c.Paiement.Mode : (ModePaiement?)null))
            .ToPagedAsync(page, pageSize);

        return Ok(result);
    }

    /// <summary>Détails d'une commande + état d'avancement (sert aussi de page de confirmation).</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<MaCommandeDetailDto>> GetById(int id)
    {
        var uid = User.GetUserId();
        var commande = await WithDetails().AsNoTracking().FirstOrDefaultAsync(c =>
            c.Id == id && c.ClientId == uid && (c.Statut != StatutCommande.EnAttente || c.Paiement != null));
        return commande is null ? NotFound() : Ok(ToDetail(commande));
    }

    /// <summary>
    /// Confirmer la commande : choisit l'adresse et le mode de paiement, contrôle puis décrémente le stock,
    /// fige les prix, crée le paiement. Le panier devient une commande EnAttente (à confirmer par l'admin).
    /// Paiement en ligne : simulé (statut Paye). Paiement à la livraison : statut EnAttente.
    /// </summary>
    [HttpPost("confirmer")]
    public async Task<ActionResult<MaCommandeDetailDto>> Confirmer(ConfirmerCommandeRequest req)
    {
        var uid = User.GetUserId();
        var adresseId = req.AdresseLivraisonId!.Value;
        var mode = req.Mode!.Value;

        if (!await db.Adresses.AnyAsync(a => a.Id == adresseId && a.ClientId == uid))
            return Problem(title: "Adresse de livraison invalide.", statusCode: StatusCodes.Status400BadRequest);

        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync<ActionResult<MaCommandeDetailDto>>(async () =>
        {
            db.ChangeTracker.Clear();

            var panier = await db.Commandes
                .Include(c => c.Lignes).ThenInclude(l => l.Produit)
                .FirstOrDefaultAsync(c => c.ClientId == uid && c.Statut == StatutCommande.EnAttente && c.Paiement == null);

            if (panier is null || panier.Lignes.Count == 0)
                return Problem(title: "Votre panier est vide.", statusCode: StatusCodes.Status400BadRequest);

            await using var tx = await db.Database.BeginTransactionAsync();

            // Décrémentation atomique : échoue si le stock a changé entre-temps.
            foreach (var ligne in panier.Lignes)
            {
                var quantite = ligne.Quantite;
                var produitId = ligne.ProduitId;
                var modifies = await db.Produits
                    .Where(p => p.Id == produitId && p.QuantiteDisponible >= quantite)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.QuantiteDisponible, p => p.QuantiteDisponible - quantite));

                if (modifies == 0)
                {
                    await tx.RollbackAsync();
                    return Problem(title: $"Stock insuffisant pour « {ligne.Produit.Nom} ». Modifiez votre panier.",
                        statusCode: StatusCodes.Status409Conflict);
                }
            }

            foreach (var ligne in panier.Lignes) ligne.PrixUnitaire = ligne.Produit.Prix; // prix figé à l'achat
            panier.MontantTotal = panier.Lignes.Sum(l => l.Quantite * l.PrixUnitaire);
            panier.Reference = ReferenceGenerator.Commande();
            panier.DateCommande = DateTime.UtcNow;
            panier.AdresseLivraisonId = adresseId;
            panier.Statut = StatutCommande.EnAttente;
            panier.Paiement = new Paiement
            {
                Reference = ReferenceGenerator.Paiement(),
                Montant = panier.MontantTotal,
                Mode = mode,
                Statut = mode == ModePaiement.EnLigne ? StatutPaiement.Paye : StatutPaiement.EnAttente
            };

            await db.SaveChangesAsync();
            await tx.CommitAsync();

            var detail = await WithDetails().AsNoTracking().FirstAsync(c => c.Id == panier.Id);
            return CreatedAtAction(nameof(GetById), new { id = panier.Id }, ToDetail(detail));
        });
    }

    /// <summary>Annuler une commande tant qu'elle est encore en attente (le stock est restitué).</summary>
    [HttpPost("{id:int}/annuler")]
    public async Task<ActionResult<MaCommandeDetailDto>> Annuler(int id)
    {
        var uid = User.GetUserId();

        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync<ActionResult<MaCommandeDetailDto>>(async () =>
        {
            db.ChangeTracker.Clear();

            var commande = await WithDetails().FirstOrDefaultAsync(c => c.Id == id && c.ClientId == uid);
            if (commande is null) return NotFound();

            if (commande.Statut == StatutCommande.EnAttente && commande.Paiement is null)
                return Problem(title: "Ceci est votre panier : utilisez DELETE /api/client/panier pour le vider.",
                    statusCode: StatusCodes.Status409Conflict);

            if (commande.Statut != StatutCommande.EnAttente)
                return Problem(
                    title: $"Annulation impossible : la commande est « {commande.Statut} ». Seules les commandes en attente peuvent être annulées.",
                    statusCode: StatusCodes.Status409Conflict);

            await using var tx = await db.Database.BeginTransactionAsync();

            foreach (var ligne in commande.Lignes)
            {
                var quantite = ligne.Quantite;
                var produitId = ligne.ProduitId;
                await db.Produits.Where(p => p.Id == produitId)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.QuantiteDisponible, p => p.QuantiteDisponible + quantite));
            }

            if (commande.Paiement is { Statut: StatutPaiement.Paye })
                commande.Paiement.Statut = StatutPaiement.Rembourse;

            commande.Statut = StatutCommande.Annulee;
            await db.SaveChangesAsync();
            await tx.CommitAsync();

            return Ok(ToDetail(commande));
        });
    }

    // ---------- helpers ----------

    private IQueryable<Commande> WithDetails() => db.Commandes
        .Include(c => c.AdresseLivraison)
        .Include(c => c.Paiement)
        .Include(c => c.Lignes).ThenInclude(l => l.Produit);

    private static List<EtapeSuiviDto> Etapes(StatutCommande statut)
    {
        if (statut == StatutCommande.Annulee)
            return [new EtapeSuiviDto(StatutCommande.EnAttente, true), new EtapeSuiviDto(StatutCommande.Annulee, true)];

        var index = Array.IndexOf(OrdreSuivi, statut);
        return OrdreSuivi.Select((s, i) => new EtapeSuiviDto(s, i <= index)).ToList();
    }

    private static MaCommandeDetailDto ToDetail(Commande c) => new(
        c.Id, c.Reference, c.DateCommande, c.Statut, c.MontantTotal,
        c.AdresseLivraison is null
            ? null
            : new AdresseDto(c.AdresseLivraison.Id, c.AdresseLivraison.Rue, c.AdresseLivraison.NumeroMaison,
                c.AdresseLivraison.CodePostal, c.AdresseLivraison.Ville, c.AdresseLivraison.Pays),
        c.Paiement is null
            ? null
            : new PaiementDto(c.Paiement.Id, c.Paiement.Reference, c.Paiement.Montant, c.Paiement.Statut, c.Paiement.Mode),
        c.Lignes.Select(l => new LigneCommandeDto(
            l.ProduitId, l.Produit.Nom, l.Quantite, l.PrixUnitaire, l.Quantite * l.PrixUnitaire)).ToList(),
        Etapes(c.Statut),
        c.Statut == StatutCommande.EnAttente && c.Paiement is not null);
}

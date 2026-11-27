using Ecommerce.Api.Data;
using Ecommerce.Api.Dtos;
using Ecommerce.Api.Models;
using Ecommerce.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Api.Controllers.Admin;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/commandes")]
public class CommandesController(AppDbContext db) : ControllerBase
{
    /// <summary>
    /// Liste des commandes (hors paniers : un panier = commande EnAttente sans paiement).
    /// Filtres : statut, client (nom/prénom), reference, dateDebut, dateFin. Tri : date | montant | client.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<CommandeListItemDto>>> GetAll(
        [FromQuery] StatutCommande? statut, [FromQuery] string? client, [FromQuery] string? reference,
        [FromQuery] DateTime? dateDebut, [FromQuery] DateTime? dateFin,
        [FromQuery] string sortBy = "date", [FromQuery] bool desc = true,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 10)
    {
        var query = db.Commandes.AsNoTracking()
            .Where(c => c.Statut != StatutCommande.EnAttente || c.Paiement != null);

        if (statut.HasValue) query = query.Where(c => c.Statut == statut.Value);

        if (!string.IsNullOrWhiteSpace(client))
        {
            var p = $"%{client.Trim()}%";
            query = query.Where(c => EF.Functions.ILike(c.Client.Nom, p) || EF.Functions.ILike(c.Client.Prenom, p));
        }
        if (!string.IsNullOrWhiteSpace(reference))
        {
            var p = $"%{reference.Trim()}%";
            query = query.Where(c => EF.Functions.ILike(c.Reference, p));
        }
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
            ("client", false) => query.OrderBy(c => c.Client.Nom).ThenBy(c => c.Client.Prenom),
            ("client", true) => query.OrderByDescending(c => c.Client.Nom).ThenByDescending(c => c.Client.Prenom),
            (_, false) => query.OrderBy(c => c.DateCommande),
            _ => query.OrderByDescending(c => c.DateCommande)
        };

        var result = await query.Select(c => new CommandeListItemDto(
                c.Id, c.Reference, c.DateCommande, c.Statut, c.MontantTotal,
                c.ClientId, c.Client.Prenom + " " + c.Client.Nom,
                c.Paiement != null ? c.Paiement.Mode : (ModePaiement?)null))
            .ToPagedAsync(page, pageSize);

        return Ok(result);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<CommandeDetailDto>> GetById(int id)
    {
        var commande = await WithDetails().AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
        return commande is null ? NotFound() : Ok(ToDetail(commande));
    }

    /// <summary>EnAttente -> Confirmee</summary>
    [HttpPost("{id:int}/confirmer")]
    public Task<ActionResult<CommandeDetailDto>> Confirmer(int id) =>
        ChangerStatut(id, [StatutCommande.EnAttente], StatutCommande.Confirmee);

    /// <summary>Confirmee -> EnPreparation</summary>
    [HttpPost("{id:int}/preparer")]
    public Task<ActionResult<CommandeDetailDto>> Preparer(int id) =>
        ChangerStatut(id, [StatutCommande.Confirmee], StatutCommande.EnPreparation);

    /// <summary>EnPreparation -> Livree (clôture)</summary>
    [HttpPost("{id:int}/cloturer")]
    public Task<ActionResult<CommandeDetailDto>> Cloturer(int id) =>
        ChangerStatut(id, [StatutCommande.EnPreparation], StatutCommande.Livree);

    /// <summary>EnAttente | Confirmee | EnPreparation -> Annulee (le stock est remis à jour)</summary>
    [HttpPost("{id:int}/annuler")]
    public Task<ActionResult<CommandeDetailDto>> Annuler(int id) =>
        ChangerStatut(id,
            [StatutCommande.EnAttente, StatutCommande.Confirmee, StatutCommande.EnPreparation],
            StatutCommande.Annulee);

    private async Task<ActionResult<CommandeDetailDto>> ChangerStatut(
        int id, StatutCommande[] statutsAutorises, StatutCommande nouveauStatut)
    {
        var commande = await WithDetails().FirstOrDefaultAsync(c => c.Id == id);
        if (commande is null) return NotFound();

        if (!statutsAutorises.Contains(commande.Statut))
            return Problem(
                title: $"Transition impossible : la commande est « {commande.Statut} », elle ne peut pas passer à « {nouveauStatut} ».",
                statusCode: StatusCodes.Status409Conflict);

        if (nouveauStatut == StatutCommande.Annulee)
        {
            // Hypothèse : le stock a été décrémenté quand le client a confirmé sa commande.
            foreach (var ligne in commande.Lignes)
                ligne.Produit.QuantiteDisponible += ligne.Quantite;

            if (commande.Paiement is { Statut: StatutPaiement.Paye })
                commande.Paiement.Statut = StatutPaiement.Rembourse;
        }
        else if (nouveauStatut == StatutCommande.Livree)
        {
            // Paiement à la livraison : encaissé au moment de la livraison.
            if (commande.Paiement is { Mode: ModePaiement.ALaLivraison, Statut: StatutPaiement.EnAttente })
                commande.Paiement.Statut = StatutPaiement.Paye;
        }

        commande.Statut = nouveauStatut;
        commande.AdministrateurId = User.GetUserId(); // admin qui traite la commande
        await db.SaveChangesAsync();

        return Ok(ToDetail(commande));
    }

    private IQueryable<Commande> WithDetails() => db.Commandes
        .Include(c => c.Client)
        .Include(c => c.AdresseLivraison)
        .Include(c => c.Paiement)
        .Include(c => c.Lignes).ThenInclude(l => l.Produit);

    private static CommandeDetailDto ToDetail(Commande c) => new(
        c.Id, c.Reference, c.DateCommande, c.Statut, c.MontantTotal,
        new ClientResumeDto(c.Client.Id, c.Client.Nom, c.Client.Prenom, c.Client.Email, c.Client.Telephone),
        c.AdresseLivraison is null
            ? null
            : new AdresseDto(c.AdresseLivraison.Id, c.AdresseLivraison.Rue, c.AdresseLivraison.NumeroMaison,
                c.AdresseLivraison.CodePostal, c.AdresseLivraison.Ville, c.AdresseLivraison.Pays),
        c.Paiement is null
            ? null
            : new PaiementDto(c.Paiement.Id, c.Paiement.Reference, c.Paiement.Montant, c.Paiement.Statut, c.Paiement.Mode),
        c.Lignes.Select(l => new LigneCommandeDto(
            l.ProduitId, l.Produit.Nom, l.Quantite, l.PrixUnitaire, l.Quantite * l.PrixUnitaire)).ToList(),
        c.AdministrateurId);
}

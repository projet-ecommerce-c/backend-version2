using System.ComponentModel.DataAnnotations;
using Ecommerce.Api.Models;

namespace Ecommerce.Api.Dtos.EspaceClient;

// ---------- Inscription / profil ----------
public class AdresseRequest
{
    [Required, MaxLength(255)] public string Rue { get; set; } = "";
    [Required, MaxLength(20)] public string NumeroMaison { get; set; } = "";
    [Required, MaxLength(20)] public string CodePostal { get; set; } = "";
    [Required, MaxLength(100)] public string Ville { get; set; } = "";
    [Required, MaxLength(100)] public string Pays { get; set; } = "";
}

public class InscriptionRequest
{
    [Required, MaxLength(100)] public string Nom { get; set; } = "";
    [Required, MaxLength(100)] public string Prenom { get; set; } = "";
    [Required, EmailAddress, MaxLength(255)] public string Email { get; set; } = "";
    [Required, MinLength(8)] public string Password { get; set; } = "";
    [MaxLength(20)] public string? Telephone { get; set; }
    /// <summary>Adresse de livraison initiale (facultative).</summary>
    public AdresseRequest? Adresse { get; set; }
}

public record MonProfilDto(int Id, string Nom, string Prenom, string Email, string? Telephone);
public record ClientAuthResponse(string Token, MonProfilDto Profil);

// ---------- Catalogue ----------
public record ProduitBoutiqueDto(
    int Id, string Nom, string? Description, decimal Prix, string? Image,
    int CategorieId, string CategorieNom, int QuantiteDisponible, bool Disponible);

public record CategorieBoutiqueDto(int Id, string Nom, string? Description, int NombreProduits);

// ---------- Panier ----------
public class AjoutPanierRequest
{
    [Range(1, int.MaxValue)] public int ProduitId { get; set; }
    [Range(1, 1000)] public int Quantite { get; set; } = 1;
}

public class ModifierQuantiteRequest
{
    [Range(1, 1000)] public int Quantite { get; set; }
}

public record LignePanierDto(
    int ProduitId, string ProduitNom, string? Image, int Quantite, decimal PrixUnitaire,
    decimal SousTotal, int StockDisponible);

public record PanierDto(int? Id, IReadOnlyList<LignePanierDto> Lignes, int NombreArticles, decimal MontantTotal);
public record ValidationPanierDto(bool Valide, IReadOnlyList<string> Problemes, PanierDto Panier);

// ---------- Commandes ----------
public class ConfirmerCommandeRequest
{
    [Required] public int? AdresseLivraisonId { get; set; }
    /// <summary>"ALaLivraison" ou "EnLigne"</summary>
    [Required] public ModePaiement? Mode { get; set; }
}

public record MaCommandeListItemDto(
    int Id, string Reference, DateTime DateCommande, StatutCommande Statut, decimal MontantTotal,
    int NombreArticles, ModePaiement? Mode);

public record EtapeSuiviDto(StatutCommande Statut, bool Atteinte);

public record MaCommandeDetailDto(
    int Id, string Reference, DateTime DateCommande, StatutCommande Statut, decimal MontantTotal,
    AdresseDto? AdresseLivraison, PaiementDto? Paiement, IReadOnlyList<LigneCommandeDto> Lignes,
    IReadOnlyList<EtapeSuiviDto> Suivi, bool Annulable);

using Ecommerce.Api.Models;

namespace Ecommerce.Api.Dtos;

public record CommandeListItemDto(
    int Id, string Reference, DateTime DateCommande, StatutCommande Statut, decimal MontantTotal,
    int ClientId, string ClientNom, ModePaiement? Mode);

public record ClientResumeDto(int Id, string Nom, string Prenom, string Email, string? Telephone);
public record LigneCommandeDto(int ProduitId, string ProduitNom, int Quantite, decimal PrixUnitaire, decimal SousTotal);
public record PaiementDto(int Id, string Reference, decimal Montant, string Statut, ModePaiement Mode);

public record CommandeDetailDto(
    int Id, string Reference, DateTime DateCommande, StatutCommande Statut, decimal MontantTotal,
    ClientResumeDto Client, AdresseDto? AdresseLivraison, PaiementDto? Paiement,
    IReadOnlyList<LigneCommandeDto> Lignes, int? AdministrateurId);

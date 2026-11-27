namespace Ecommerce.Api.Dtos;

public record ClientListItemDto(
    int Id, string Nom, string Prenom, string Email, string? Telephone, bool EstActif, int NombreCommandes);

public record ClientDetailDto(
    int Id, string Nom, string Prenom, string Email, string? Telephone, bool EstActif,
    IReadOnlyList<AdresseDto> Adresses, int NombreCommandes, decimal TotalDepense);

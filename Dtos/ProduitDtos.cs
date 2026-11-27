using System.ComponentModel.DataAnnotations;

namespace Ecommerce.Api.Dtos;

public class ProduitRequest
{
    [Required, MaxLength(200)] public string Nom { get; set; } = "";
    public string? Description { get; set; }
    [Range(0, int.MaxValue)] public int QuantiteDisponible { get; set; }
    [Range(typeof(decimal), "0", "99999999")] public decimal Prix { get; set; }
    [MaxLength(500)] public string? Image { get; set; }
    [Required] public int CategorieId { get; set; }
}

public record ProduitDto(
    int Id, string Nom, string? Description, int QuantiteDisponible, decimal Prix,
    string? Image, int CategorieId, string CategorieNom, bool EnRupture);

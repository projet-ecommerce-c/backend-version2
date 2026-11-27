using System.ComponentModel.DataAnnotations;

namespace Ecommerce.Api.Dtos;

public class CategorieRequest
{
    [Required, MaxLength(100)] public string Nom { get; set; } = "";
    public string? Description { get; set; }
}

public record CategorieDto(int Id, string Nom, string? Description, int NombreProduits);

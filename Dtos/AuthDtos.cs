using System.ComponentModel.DataAnnotations;

namespace Ecommerce.Api.Dtos;

public class LoginRequest
{
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required] public string Password { get; set; } = "";
}

public class UpdateProfilRequest
{
    [Required, MaxLength(100)] public string Nom { get; set; } = "";
    [Required, MaxLength(100)] public string Prenom { get; set; } = "";
    [MaxLength(20)] public string? Telephone { get; set; }
}

public class ChangePasswordRequest
{
    [Required] public string AncienMotDePasse { get; set; } = "";
    [Required, MinLength(8)] public string NouveauMotDePasse { get; set; } = "";
}

public record AdminProfilDto(int Id, string Nom, string Prenom, string Email, string? Telephone);
public record AuthResponse(string Token, AdminProfilDto Profil);
public class RegisterAdminRequest
{
    [Required]
    public string Nom { get; set; } = string.Empty;

    [Required]
    public string Prenom { get; set; } = string.Empty;

    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(8)]
    public string Password { get; set; } = string.Empty;

    public string? Telephone { get; set; }
}
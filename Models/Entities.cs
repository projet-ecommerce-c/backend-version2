
using System.ComponentModel.DataAnnotations;

namespace Ecommerce.Api.Models;

public abstract class Utilisateur
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Le nom est obligatoire.")]
    [StringLength(100, MinimumLength = 2)]
    public string Nom { get; set; } = "";

    [Required(ErrorMessage = "Le prénom est obligatoire.")]
    [StringLength(100, MinimumLength = 2)]
    public string Prenom { get; set; } = "";

    [Required(ErrorMessage = "L'email est obligatoire.")]
    [EmailAddress(ErrorMessage = "Format d'email invalide.")]
    [StringLength(254)]
    public string Email { get; set; } = "";

    [Required]
    [StringLength(255, MinimumLength = 20)]
    public string MotDePasseHash { get; set; } = "";

    [Phone(ErrorMessage = "Numéro de téléphone invalide.")]
    [StringLength(8, MinimumLength = 8, ErrorMessage = "Le numéro de téléphone doit contenir exactement 8 chiffres.")]
    public string? Telephone { get; set; }
}

public class Client : Utilisateur
{
    public bool EstActif { get; set; } = true;

    public List<Adresse> Adresses { get; set; } = [];
    public List<Commande> Commandes { get; set; } = [];
}

public class Administrateur : Utilisateur
{
    public List<Categorie> Categories { get; set; } = [];
    public List<Produit> Produits { get; set; } = [];
    public List<Commande> CommandesTraitees { get; set; } = [];
}

public class Adresse
{
    public int Id { get; set; }

    [Required]
    [StringLength(150, MinimumLength = 2)]
    public string Rue { get; set; } = "";

    [Required]
    [StringLength(20)]
    public string NumeroMaison { get; set; } = "";

    [Required]
    [StringLength(10)]
    public string CodePostal { get; set; } = "";

    [Required]
    [StringLength(100)]
    public string Ville { get; set; } = "";

    [Required]
    [StringLength(100)]
    public string Pays { get; set; } = "";

    [Range(1, int.MaxValue)]
    public int ClientId { get; set; }

    public Client Client { get; set; } = null!;
}

public class Categorie
{
    public int Id { get; set; }

    [Required]
    [StringLength(100, MinimumLength = 2)]
    public string Nom { get; set; } = "";

    [StringLength(500)]
    public string? Description { get; set; }

    [Range(1, int.MaxValue)]
    public int AdministrateurId { get; set; }

    public Administrateur Administrateur { get; set; } = null!;

    public List<Produit> Produits { get; set; } = [];
}

public class Produit
{
    public int Id { get; set; }

    [Required]
    [StringLength(150, MinimumLength = 2)]
    public string Nom { get; set; } = "";

    [StringLength(1000)]
    public string? Description { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "La quantité ne peut pas être négative.")]
    public int QuantiteDisponible { get; set; }

    [Range(typeof(decimal), "0.01", "999999999.99",
        ErrorMessage = "Le prix doit être supérieur à zéro.")]
    public decimal Prix { get; set; }

    [StringLength(500)]
    public string? Image { get; set; }

    [Range(1, int.MaxValue)]
    public int CategorieId { get; set; }

    public Categorie Categorie { get; set; } = null!;

    [Range(1, int.MaxValue)]
    public int AdministrateurId { get; set; }

    public Administrateur Administrateur { get; set; } = null!;

    public List<LigneCommande> Lignes { get; set; } = [];
}

public class Commande
{
    public int Id { get; set; }

    public DateTime DateCommande { get; set; } = DateTime.UtcNow;

    [Required]
    [StringLength(50)]
    public string Reference { get; set; } = "";

    public StatutCommande Statut { get; set; } = StatutCommande.EnAttente;

    [Range(typeof(decimal), "0", "999999999.99")]
    public decimal MontantTotal { get; set; }

    [Range(1, int.MaxValue)]
    public int ClientId { get; set; }

    public Client Client { get; set; } = null!;

    public int? AdresseLivraisonId { get; set; }

    public Adresse? AdresseLivraison { get; set; }

    public int? AdministrateurId { get; set; }

    public Administrateur? Administrateur { get; set; }

    public List<LigneCommande> Lignes { get; set; } = [];

    public Paiement? Paiement { get; set; }
}

public class LigneCommande
{
    public int Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "La quantité doit être supérieure à zéro.")]
    public int Quantite { get; set; }

    [Range(typeof(decimal), "0.01", "999999999.99")]
    public decimal PrixUnitaire { get; set; }

    [Range(1, int.MaxValue)]
    public int CommandeId { get; set; }

    public Commande Commande { get; set; } = null!;

    [Range(1, int.MaxValue)]
    public int ProduitId { get; set; }

    public Produit Produit { get; set; } = null!;
}

public class Paiement
{
    public int Id { get; set; }

    [Required]
    [StringLength(50)]
    public string Reference { get; set; } = "";

    [Range(typeof(decimal), "0.01", "999999999.99")]
    public decimal Montant { get; set; }

    [Required]
    [StringLength(30)]
    public string Statut { get; set; } = StatutPaiement.EnAttente;

    public ModePaiement Mode { get; set; }

    [Range(1, int.MaxValue)]
    public int CommandeId { get; set; }

    public Commande Commande { get; set; } = null!;
}

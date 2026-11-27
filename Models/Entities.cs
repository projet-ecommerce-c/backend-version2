namespace Ecommerce.Api.Models;

public abstract class Utilisateur
{
    public int Id { get; set; }
    public string Nom { get; set; } = "";
    public string Prenom { get; set; } = "";
    public string Email { get; set; } = "";
    public string MotDePasseHash { get; set; } = "";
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
    public string Rue { get; set; } = "";
    public string NumeroMaison { get; set; } = "";
    public string CodePostal { get; set; } = "";
    public string Ville { get; set; } = "";
    public string Pays { get; set; } = "";
    public int ClientId { get; set; }
    public Client Client { get; set; } = null!;
}

public class Categorie
{
    public int Id { get; set; }
    public string Nom { get; set; } = "";
    public string? Description { get; set; }
    public int AdministrateurId { get; set; }
    public Administrateur Administrateur { get; set; } = null!;
    public List<Produit> Produits { get; set; } = [];
}

public class Produit
{
    public int Id { get; set; }
    public string Nom { get; set; } = "";
    public string? Description { get; set; }
    public int QuantiteDisponible { get; set; }
    public decimal Prix { get; set; }
    public string? Image { get; set; }
    public int CategorieId { get; set; }
    public Categorie Categorie { get; set; } = null!;
    public int AdministrateurId { get; set; }
    public Administrateur Administrateur { get; set; } = null!;
    public List<LigneCommande> Lignes { get; set; } = [];
}

public class Commande
{
    public int Id { get; set; }
    public DateTime DateCommande { get; set; } = DateTime.UtcNow;
    public string Reference { get; set; } = "";
    public StatutCommande Statut { get; set; } = StatutCommande.EnAttente;
    public decimal MontantTotal { get; set; }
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
    public int Quantite { get; set; }
    public decimal PrixUnitaire { get; set; }
    public int CommandeId { get; set; }
    public Commande Commande { get; set; } = null!;
    public int ProduitId { get; set; }
    public Produit Produit { get; set; } = null!;
}

public class Paiement
{
    public int Id { get; set; }
    public string Reference { get; set; } = "";
    public decimal Montant { get; set; }
    public string Statut { get; set; } = StatutPaiement.EnAttente;
    public ModePaiement Mode { get; set; }
    public int CommandeId { get; set; }
    public Commande Commande { get; set; } = null!;
}

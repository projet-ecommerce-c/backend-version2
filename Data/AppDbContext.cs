using Ecommerce.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Api.Data;

/// <summary>
/// Mappe les entités sur le schéma SQL déjà créé sur Neon (schema_neon.sql).
/// Les noms de colonnes en snake_case sont gérés par UseSnakeCaseNamingConvention() (Program.cs).
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Utilisateur> Utilisateurs => Set<Utilisateur>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<Administrateur> Administrateurs => Set<Administrateur>();
    public DbSet<Adresse> Adresses => Set<Adresse>();
    public DbSet<Categorie> Categories => Set<Categorie>();
    public DbSet<Produit> Produits => Set<Produit>();
    public DbSet<Commande> Commandes => Set<Commande>();
    public DbSet<LigneCommande> LignesCommande => Set<LigneCommande>();
    public DbSet<Paiement> Paiements => Set<Paiement>();
    public DbSet<ProduitEmbedding> ProduitEmbeddings
    => Set<ProduitEmbedding>();

public DbSet<CategorieEmbedding> CategorieEmbeddings
    => Set<CategorieEmbedding>();
    protected override void OnModelCreating(ModelBuilder b)
    {
        // Héritage : table par type (utilisateurs / clients / administrateurs)
        b.Entity<Utilisateur>(e =>
        {
            e.ToTable("utilisateurs");
            e.UseTptMappingStrategy();
            e.HasIndex(u => u.Email).IsUnique();
        });
        b.Entity<Client>().ToTable("clients");
        b.Entity<Administrateur>().ToTable("administrateurs");

        b.Entity<Adresse>(e =>
        {
            e.ToTable("adresses");
            e.HasOne(a => a.Client).WithMany(c => c.Adresses)
                .HasForeignKey(a => a.ClientId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Categorie>(e =>
        {
            e.ToTable("categories");
            e.HasIndex(c => c.Nom).IsUnique();
            e.HasOne(c => c.Administrateur).WithMany(a => a.Categories)
                .HasForeignKey(c => c.AdministrateurId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Produit>(e =>
        {
            e.ToTable("produits");
            e.Property(p => p.Prix).HasPrecision(10, 2);
            e.HasOne(p => p.Categorie).WithMany(c => c.Produits)
                .HasForeignKey(p => p.CategorieId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(p => p.Administrateur).WithMany(a => a.Produits)
                .HasForeignKey(p => p.AdministrateurId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Commande>(e =>
        {
            e.ToTable("commandes");
            e.Property(c => c.Statut).HasConversion<string>().HasMaxLength(20);
            e.Property(c => c.MontantTotal).HasPrecision(12, 2);
            e.HasIndex(c => c.Reference).IsUnique();
            e.HasOne(c => c.Client).WithMany(c => c.Commandes)
                .HasForeignKey(c => c.ClientId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(c => c.AdresseLivraison).WithMany()
                .HasForeignKey(c => c.AdresseLivraisonId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(c => c.Administrateur).WithMany(a => a.CommandesTraitees)
                .HasForeignKey(c => c.AdministrateurId).OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<LigneCommande>(e =>
        {
            e.ToTable("lignes_commande");
            e.Property(l => l.PrixUnitaire).HasPrecision(10, 2);
            e.HasOne(l => l.Commande).WithMany(c => c.Lignes)
                .HasForeignKey(l => l.CommandeId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(l => l.Produit).WithMany(p => p.Lignes)
                .HasForeignKey(l => l.ProduitId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Paiement>(e =>
        {
            e.ToTable("paiements");
            e.Property(p => p.Montant).HasPrecision(12, 2);
            e.Property(p => p.Mode).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(p => p.Reference).IsUnique();
            e.HasOne(p => p.Commande).WithOne(c => c.Paiement)
                .HasForeignKey<Paiement>(p => p.CommandeId).OnDelete(DeleteBehavior.Cascade);
        });
        // Embeddings des produits
b.Entity<ProduitEmbedding>(e =>
{
    e.ToTable("produit_emb");

    e.HasKey(x => x.Id);

    e.HasIndex(x => x.ProduitId).IsUnique();

    e.Property(x => x.Embedding)
        .HasColumnType("vector(1024)");

    e.Property(x => x.ModelName)
        .HasMaxLength(100);

    e.Property(x => x.SourceHash)
        .HasMaxLength(64);

    e.HasOne(x => x.Produit)
        .WithMany()
        .HasForeignKey(x => x.ProduitId)
        .OnDelete(DeleteBehavior.Cascade);
});

// Embeddings des catégories
b.Entity<CategorieEmbedding>(e =>
{
    e.ToTable("categorie_emb");

    e.HasKey(x => x.Id);

    e.HasIndex(x => x.CategorieId).IsUnique();

    e.Property(x => x.Embedding)
        .HasColumnType("vector(1024)");

    e.Property(x => x.ModelName)
        .HasMaxLength(100);

    e.Property(x => x.SourceHash)
        .HasMaxLength(64);

    e.HasOne(x => x.Categorie)
        .WithMany()
        .HasForeignKey(x => x.CategorieId)
        .OnDelete(DeleteBehavior.Cascade);
});
    }

}

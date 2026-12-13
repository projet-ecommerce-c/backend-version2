
using System.Security.Cryptography;
using System.Text;
using Ecommerce.Api.Data;
using Microsoft.EntityFrameworkCore;
using Pgvector;

namespace Ecommerce.Api.Services.AI;

public class ProductEmbeddingService
{
    private readonly AppDbContext _db;
    private readonly OllamaClient _ollama;
    private readonly ILogger<ProductEmbeddingService> _logger;

    public ProductEmbeddingService(
        AppDbContext db,
        OllamaClient ollama,
        ILogger<ProductEmbeddingService> logger)
    {
        _db = db;
        _ollama = ollama;
        _logger = logger;
    }

    public async Task<object> IndexAllAsync(
        CancellationToken cancellationToken = default)
    {
        // 1. Récupérer les produits et leurs catégories
        var produits = await _db.Produits
            .AsNoTracking()
            .Include(p => p.Categorie)
            .ToListAsync(cancellationToken);

        // 2. Charger les embeddings déjà enregistrés
        var embeddingsExistants = await _db.ProduitEmbeddings
            .ToDictionaryAsync(
                e => e.ProduitId,
                cancellationToken);

        int indexed = 0;
        int skipped = 0;

        foreach (var produit in produits)
        {
            // 3. Construire le texte descriptif
            var texte = $"""
                Nom du produit : {produit.Nom}
                Description : {produit.Description ?? ""}
                Catégorie : {produit.Categorie.Nom}
                Description de la catégorie :
                {produit.Categorie.Description ?? ""}
                """;

            // 4. Calculer le hash du contenu
            var hash = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(texte)));

            // 5. Éviter de recalculer un embedding inchangé
            if (embeddingsExistants.TryGetValue(
                    produit.Id, out var embeddingExistant))
            {
                if (embeddingExistant.SourceHash == hash &&
                    embeddingExistant.ModelName == "bge-m3")
                {
                    skipped++;
                    continue;
                }
            }

            // 6. Générer le vecteur avec BGE-M3
            var vector = await _ollama.EmbedAsync(
                texte, cancellationToken);

            // 7. Créer ou mettre à jour l'embedding
            if (embeddingExistant is null)
            {
                embeddingExistant = new Models.ProduitEmbedding
                {
                    ProduitId = produit.Id
                };

                _db.ProduitEmbeddings.Add(embeddingExistant);
            }

            embeddingExistant.Embedding = new Vector(vector);
            embeddingExistant.ModelName = "bge-m3";
            embeddingExistant.SourceHash = hash;
            embeddingExistant.IndexedAt = DateTime.UtcNow;
            // 8. Enregistrer dans PostgreSQL
            await _db.SaveChangesAsync(cancellationToken);

            indexed++;

            _logger.LogInformation(
                "Embedding généré pour le produit {ProduitId}: {Nom}",
                produit.Id,
                produit.Nom);
        }

        return new
        {
            TotalProduits = produits.Count,
            Indexed = indexed,
            Skipped = skipped,
            Model = "bge-m3",
            Dimensions = 1024
        };
    }
}

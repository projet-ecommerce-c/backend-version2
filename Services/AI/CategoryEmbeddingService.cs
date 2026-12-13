
using System.Security.Cryptography;
using System.Text;
using Ecommerce.Api.Data;
using Ecommerce.Api.Models;
using Microsoft.EntityFrameworkCore;
using Pgvector;

namespace Ecommerce.Api.Services.AI;

public class CategoryEmbeddingService
{
    private readonly AppDbContext _db;
    private readonly OllamaClient _ollama;
    private readonly ILogger<CategoryEmbeddingService> _logger;

    public CategoryEmbeddingService(
        AppDbContext db,
        OllamaClient ollama,
        ILogger<CategoryEmbeddingService> logger)
    {
        _db = db;
        _ollama = ollama;
        _logger = logger;
    }

    public async Task<object> IndexAllAsync(
        CancellationToken cancellationToken = default)
    {
        // 1. Récupérer toutes les catégories
        var categories = await _db.Categories
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        // 2. Charger les embeddings existants
        var embeddingsExistants = await _db.CategorieEmbeddings
            .ToDictionaryAsync(
                e => e.CategorieId,
                cancellationToken);

        int indexed = 0;
        int skipped = 0;

        foreach (var categorie in categories)
        {
            // 3. Construire le texte descriptif
            var texte = $"""
                Nom de la catégorie : {categorie.Nom}
                Description de la catégorie :
                {categorie.Description ?? ""}
                """;

            // 4. Calculer le hash
            var hash = Convert.ToHexString(
                SHA256.HashData(
                    Encoding.UTF8.GetBytes(texte)));

            // 5. Vérifier si l'embedding est déjà à jour
            CategorieEmbedding embeddingExistant = null!;

            if (embeddingsExistants.TryGetValue(
                    categorie.Id, out var existing))
            {
                embeddingExistant = existing;

                if (embeddingExistant.SourceHash == hash &&
                    embeddingExistant.ModelName == "bge-m3")
                {
                    skipped++;
                    continue;
                }
            }

            // 6. Générer l'embedding avec BGE-M3
            var vector = await _ollama.EmbedAsync(
                texte,
                cancellationToken);

            // 7. Créer ou mettre à jour l'embedding
            if (embeddingExistant == null)
            {
                embeddingExistant = new CategorieEmbedding
                {
                    CategorieId = categorie.Id
                };

                _db.CategorieEmbeddings.Add(embeddingExistant);
            }

            embeddingExistant.Embedding = new Vector(vector);
            embeddingExistant.ModelName = "bge-m3";
            embeddingExistant.SourceHash = hash;
            embeddingExistant.IndexedAt = DateTime.UtcNow;

            indexed++;

            _logger.LogInformation(
                "Embedding généré pour la catégorie {CategorieId}: {Nom}",
                categorie.Id,
                categorie.Nom);
        }

        // 8. Enregistrer les modifications
        await _db.SaveChangesAsync(cancellationToken);

        return new
        {
            TotalCategories = categories.Count,
            Indexed = indexed,
            Skipped = skipped,
            Model = "bge-m3",
            Dimensions = 1024
        };
    }
}

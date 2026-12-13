using System.Text.RegularExpressions;
using Ecommerce.Api.Data;
using Microsoft.EntityFrameworkCore;
using Pgvector;
using Pgvector.EntityFrameworkCore;

namespace Ecommerce.Api.Services.AI;

public class ProductCategoryMatcher
{
    private readonly AppDbContext _db;
    private readonly OllamaClient _ollama;

    private static readonly HashSet<string> StopWords = new(
        new[]
        {
            "je", "cherche", "recherche", "veux", "voudrais",
            "un", "une", "des", "du", "de", "la", "le", "les",
            "pour", "avec", "dans", "sur", "et", "ou",
            "aux", "au", "en", "mon", "ma", "mes",
            "jouer", "joue", "jeux", "jeu", "video", "vidéo",
            "pas", "cher", "chere", "chers", "cheres",
            "moins", "plus", "tres", "assez",
            "meilleur", "meilleure", "bon", "bonne",
            "prix", "budget", "economique", "abordable",
            "disponible", "stock", "entre", "maximum", "minimum"
        },
        StringComparer.OrdinalIgnoreCase
    );

    public ProductCategoryMatcher(
        AppDbContext db,
        OllamaClient ollama)
    {
        _db = db;
        _ollama = ollama;
    }

    public async Task<CategoryScore?> FindBestCategoryAsync(
        string query,
        CancellationToken cancellationToken = default)
    {
        // 1. Extraire les mots importants
        var keywords = Regex.Matches(
                query.ToLowerInvariant(),
                @"[\p{L}\p{N}]+")
            .Select(m => m.Value)
            .Where(word => word.Length >= 3)
            .Where(word => !StopWords.Contains(word))
            .Distinct()
            .ToList();

        if (keywords.Count == 0)
            return null;

        // 2. Charger les catégories indexées
        var categories = await _db.CategorieEmbeddings
            .AsNoTracking()
            .Select(c => new
            {
                c.CategorieId,
                NomCategorie = c.Categorie.Nom
            })
            .ToListAsync(cancellationToken);

        if (categories.Count == 0)
            return null;

        // 3. Stocker les scores par catégorie
        var scores = categories.ToDictionary(
            c => c.CategorieId,
            c => new CategoryScore
            {
                CategorieId = c.CategorieId,
                CategorieNom = c.NomCategorie
            });

        // 4. Comparer chaque mot avec toutes les catégories
        foreach (var keyword in keywords)
        {
            var embedding = await _ollama.EmbedAsync(
                keyword,
                cancellationToken);

            var vector = new Vector(embedding);

            var similarities = await _db.CategorieEmbeddings
                .AsNoTracking()
                .Select(c => new
                {
                    c.CategorieId,
                    Distance = c.Embedding.CosineDistance(vector)
                })
                .ToListAsync(cancellationToken);

            foreach (var result in similarities)
            {
                if (!scores.TryGetValue(
                        result.CategorieId, out var category))
                    continue;

                var similarity = 1.0 - (double)result.Distance;

                category.KeywordSimilarities.Add(similarity);
            }
        }

        // 5. Calculer le score global
        var rankedCategories = scores.Values
            .Select(category =>
            {
                var topScores = category.KeywordSimilarities
                    .OrderByDescending(s => s)
                    .Take(2)
                    .ToList();

                if (topScores.Count == 0)
                    return category;

                // Le meilleur mot compte davantage
                // Le deuxième mot apporte un bonus
                category.Similarity = topScores.Count == 1
                    ? topScores[0]
                    : (topScores[0] * 0.70) +
                      (topScores[1] * 0.30);

                return category;
            })
            .OrderByDescending(c => c.Similarity)
            .ToList();

        // 6. Toujours choisir la catégorie ayant le score maximal
        return rankedCategories.FirstOrDefault();
    }
}

public class CategoryScore
{
    public int CategorieId { get; set; }

    public string CategorieNom { get; set; } = string.Empty;

    public List<double> KeywordSimilarities { get; set; } = [];

    public double Similarity { get; set; }
}

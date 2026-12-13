
using Ecommerce.Api.Data;
using Ecommerce.Api.Models;
using Microsoft.EntityFrameworkCore;
using Pgvector;
using Pgvector.EntityFrameworkCore;

namespace Ecommerce.Api.Services.AI;

public class ProductSemanticSearchService
{
    private readonly AppDbContext _db;
    private readonly OllamaClient _ollama;
    private readonly ProductSearchQueryAnalyzer _analyzer;
    private readonly ProductCategoryMatcher _categoryMatcher;

    public ProductSemanticSearchService(
        AppDbContext db,
        OllamaClient ollama,
        ProductSearchQueryAnalyzer analyzer,
        ProductCategoryMatcher categoryMatcher)
    {
        _db = db;
        _ollama = ollama;
        _analyzer = analyzer;
        _categoryMatcher = categoryMatcher;
    }

    public async Task<object> SearchAsync(
        string query,
        CancellationToken cancellationToken = default)
    {
        // 1. Analyse de la requête
        var criteria = _analyzer.Analyze(query);

        // 2. Détection de la catégorie (informatif uniquement)
        var categoryMatch = await _categoryMatcher.FindBestCategoryAsync(
            criteria.SemanticQuery,
            cancellationToken);

        // 3. Génération de l'embedding de la requête complète
        var embedding = await _ollama.EmbedAsync(
            criteria.SemanticQuery,
            cancellationToken);

        var queryVector = new Vector(embedding);

        // 4. Recherche dans TOUTES les catégories
        var productQuery = _db.ProduitEmbeddings
            .AsNoTracking()
            .Where(e => e.ModelName == "bge-m3");

        // 5. Filtre du prix minimum
        if (criteria.MinPrice.HasValue)
        {
            productQuery = productQuery.Where(
                e => e.Produit.Prix >= criteria.MinPrice.Value);
        }

        // 6. Filtre du prix maximum
        if (criteria.MaxPrice.HasValue)
        {
            productQuery = productQuery.Where(
                e => e.Produit.Prix <= criteria.MaxPrice.Value);
        }

        // 7. Filtre des produits disponibles
        if (criteria.InStockOnly)
        {
            productQuery = productQuery.Where(
                e => e.Produit.QuantiteDisponible > 0);
        }

        // 8. Calcul de la similarité vectorielle
        var candidates = await productQuery
            .Select(e => new
            {
                Produit = e.Produit,
                Similarity = 1.0 - e.Embedding.CosineDistance(queryVector)
            })
            .OrderByDescending(x => x.Similarity)
            .Take(50)
            .ToListAsync(cancellationToken);

        // 9. Seuil minimum de similarité
        var relevantProducts = candidates
            .Where(x => x.Similarity >= 0.50)
            .ToList();

        // 10. Chargement et préparation des produits
        var products = relevantProducts
            .Select(x => new
            {
                id = x.Produit.Id,
                nom = x.Produit.Nom,
                description = x.Produit.Description,
                prix = x.Produit.Prix,
                quantiteDisponible = x.Produit.QuantiteDisponible,
                image = x.Produit.Image,
                categorie = x.Produit.Categorie != null
                    ? x.Produit.Categorie.Nom
                    : null,
                similarity = Math.Round(x.Similarity, 4)
            });

        // 11. Tri selon l'intention de prix
        var sortedProducts = criteria.PriceIntent switch
        {
            ProductPriceIntent.Cheapest =>
                products.OrderBy(p => p.prix),

            ProductPriceIntent.Budget =>
                products.OrderBy(p => p.prix),

            ProductPriceIntent.BestValue =>
                products.OrderByDescending(p => p.similarity)
                    .ThenBy(p => p.prix),

            _ =>
                products.OrderByDescending(p => p.similarity)
        };

        var finalProducts = sortedProducts
            .Take(5)
            .ToList();

        // 12. Résultat
        return new
        {
            query,
            semanticQuery = criteria.SemanticQuery,

            selectedCategory = categoryMatch == null
                ? null
                : new
                {
                    id = categoryMatch.CategorieId,
                    nom = categoryMatch.CategorieNom,
                    similarity = Math.Round(
                        categoryMatch.Similarity, 4)
                },

            filters = new
            {
                minPrice = criteria.MinPrice,
                maxPrice = criteria.MaxPrice,
                inStockOnly = criteria.InStockOnly,
                priceIntent = criteria.PriceIntent.ToString()
            },

            total = finalProducts.Count,
            products = finalProducts
        };
    }
}

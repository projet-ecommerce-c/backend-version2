
using System.Globalization;
using System.Text.RegularExpressions;

namespace Ecommerce.Api.Services.AI;

public enum ProductPriceIntent
{
    None,
    Cheapest,
    Budget,
    BestValue
}

public class ProductSearchCriteria
{
    public string SemanticQuery { get; set; } = string.Empty;

    public decimal? MinPrice { get; set; }

    public decimal? MaxPrice { get; set; }

    public bool InStockOnly { get; set; }

    public ProductPriceIntent PriceIntent { get; set; }
}

public class ProductSearchQueryAnalyzer
{
    public ProductSearchCriteria Analyze(string query)
    {
        var criteria = new ProductSearchCriteria
        {
            SemanticQuery = query.Trim()
        };

        var text = query.ToLowerInvariant();

        // 1. Détecter les prix entre deux montants.
        var betweenMatch = Regex.Match(
            text,
            @"(?:entre|de)\s*(\d+(?:[.,]\d+)?)\s*(?:tnd|dt|dinars?)?\s*(?:et|à|a|-)\s*(\d+(?:[.,]\d+)?)"
        );

        if (betweenMatch.Success)
        {
            var first = ParsePrice(betweenMatch.Groups[1].Value);
            var second = ParsePrice(betweenMatch.Groups[2].Value);

            criteria.MinPrice = Math.Min(first, second);
            criteria.MaxPrice = Math.Max(first, second);
        }
        else
        {
            // 2. Prix maximum.
            var maxMatch = Regex.Match(
                text,
                @"(?:moins de|inférieur(?:e)? à|maximum|max(?:imum)? de|au plus|ne dépasse pas|jusqu'à|jusqua)\s*(\d+(?:[.,]\d+)?)"
            );

            if (maxMatch.Success)
            {
                criteria.MaxPrice = ParsePrice(maxMatch.Groups[1].Value);
            }

            // 3. Prix minimum.
            var minMatch = Regex.Match(
                text,
                @"(?:plus de|supérieur(?:e)? à|minimum|min(?:imum)? de|au moins|à partir de)\s*(\d+(?:[.,]\d+)?)"
            );

            if (minMatch.Success)
            {
                criteria.MinPrice = ParsePrice(minMatch.Groups[1].Value);
            }
        }

        // 4. Disponibilité.
        criteria.InStockOnly =
            Regex.IsMatch(
                text,
                @"\b(?:disponible(?:s)?|en stock|en-stock|disponibilité)\b"
            );

        // 5. Intention de prix.
        if (Regex.IsMatch(
            text,
            @"\b(?:pas cher|pas chère|moins cher|moins chère|économique|economique|abordable|petit budget|budget limité|budget reduit)\b"))
        {
            criteria.PriceIntent = ProductPriceIntent.Cheapest;
        }
        else if (Regex.IsMatch(
            text,
            @"\b(?:meilleur rapport qualité.?prix|bon rapport qualité.?prix|rapport qualité.?prix)\b"))
        {
            criteria.PriceIntent = ProductPriceIntent.BestValue;
        }
        else if (Regex.IsMatch(
            text,
            @"\b(?:prix raisonnable|prix modéré|prix modere|budget moyen)\b"))
        {
            criteria.PriceIntent = ProductPriceIntent.Budget;
        }

        // 6. Nettoyer la requête avant de générer l'embedding.
        var semanticQuery = query;

        if (betweenMatch.Success)
            semanticQuery = semanticQuery.Replace(
                betweenMatch.Value, "", StringComparison.OrdinalIgnoreCase);

        semanticQuery = Regex.Replace(
            semanticQuery,
            @"(?:moins de|inférieur(?:e)? à|maximum|max(?:imum)? de|au plus|ne dépasse pas|jusqu'à|jusqua|plus de|supérieur(?:e)? à|minimum|min(?:imum)? de|au moins|à partir de)\s*\d+(?:[.,]\d+)?\s*(?:tnd|dt|dinars?)?",
            "",
            RegexOptions.IgnoreCase
        );

        semanticQuery = Regex.Replace(
            semanticQuery,
            @"\b(?:pas cher|pas chère|moins cher|moins chère|économique|economique|abordable|petit budget|budget limité|budget reduit|prix raisonnable|prix modéré|prix modere|budget moyen|meilleur rapport qualité.?prix|bon rapport qualité.?prix|rapport qualité.?prix|disponible(?:s)?|en stock|en-stock|disponibilité)\b",
            "",
            RegexOptions.IgnoreCase
        );

        semanticQuery = Regex.Replace(semanticQuery, @"\s+", " ").Trim();

        // Éviter une requête vide après extraction.
        criteria.SemanticQuery = string.IsNullOrWhiteSpace(semanticQuery)
            ? query.Trim()
            : semanticQuery;

        return criteria;
    }

    private static decimal ParsePrice(string value)
    {
        return decimal.Parse(
            value.Replace(',', '.'),
            CultureInfo.InvariantCulture
        );
    }
}

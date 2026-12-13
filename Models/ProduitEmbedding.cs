using Pgvector;

namespace Ecommerce.Api.Models;

public class ProduitEmbedding
{
    public long Id { get; set; }

    public int ProduitId { get; set; }

    public Vector Embedding { get; set; } = null!;

    public string ModelName { get; set; } = "bge-m3";

    public string? SourceHash { get; set; }

    public DateTime IndexedAt { get; set; }

    public Produit Produit { get; set; } = null!;
}
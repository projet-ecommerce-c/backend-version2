using Pgvector;

namespace Ecommerce.Api.Models;

public class CategorieEmbedding
{
    public long Id { get; set; }

    public int CategorieId { get; set; }

    public Vector Embedding { get; set; } = null!;

    public string ModelName { get; set; } = "bge-m3";

    public string? SourceHash { get; set; }

    public DateTime IndexedAt { get; set; }

    public Categorie Categorie { get; set; } = null!;
}
using System.Linq.Expressions;
using Ecommerce.Api.Data;
using Ecommerce.Api.Dtos;
using Ecommerce.Api.Dtos.EspaceClient;
using Ecommerce.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Api.Controllers.EspaceClient;

/// <summary>Consultation des produits et catégories (public : pas besoin d'être connecté).</summary>
[ApiController]
[AllowAnonymous]
[Route("api/catalogue")]
public class CatalogueController(AppDbContext db) : ControllerBase
{
    private static readonly Expression<Func<Produit, ProduitBoutiqueDto>> ToDto = p => new ProduitBoutiqueDto(
        p.Id, p.Nom, p.Description, p.Prix, p.Image, p.CategorieId, p.Categorie.Nom,
        p.QuantiteDisponible, p.QuantiteDisponible > 0);

    /// <summary>Liste paginée : recherche, filtres (catégorie, prix, disponibilité) et tri (nom | prix).</summary>
    [HttpGet("produits")]
    public async Task<ActionResult<PagedResult<ProduitBoutiqueDto>>> GetProduits(
        [FromQuery] string? search, [FromQuery] int? categorieId,
        [FromQuery] decimal? prixMin, [FromQuery] decimal? prixMax, [FromQuery] bool disponibleSeulement = false,
        [FromQuery] string sortBy = "nom", [FromQuery] bool desc = false,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 12)
    {
        var query = db.Produits.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim()}%";
            query = query.Where(p => EF.Functions.ILike(p.Nom, pattern) ||
                                     (p.Description != null && EF.Functions.ILike(p.Description, pattern)));
        }
        if (categorieId.HasValue) query = query.Where(p => p.CategorieId == categorieId.Value);
        if (prixMin.HasValue) query = query.Where(p => p.Prix >= prixMin.Value);
        if (prixMax.HasValue) query = query.Where(p => p.Prix <= prixMax.Value);
        if (disponibleSeulement) query = query.Where(p => p.QuantiteDisponible > 0);

        query = (sortBy.ToLowerInvariant(), desc) switch
        {
            ("prix", false) => query.OrderBy(p => p.Prix),
            ("prix", true) => query.OrderByDescending(p => p.Prix),
            (_, true) => query.OrderByDescending(p => p.Nom),
            _ => query.OrderBy(p => p.Nom)
        };

        return Ok(await query.Select(ToDto).ToPagedAsync(page, pageSize));
    }

    [HttpGet("produits/{id:int}")]
    public async Task<ActionResult<ProduitBoutiqueDto>> GetProduit(int id)
    {
        var dto = await db.Produits.AsNoTracking().Where(p => p.Id == id).Select(ToDto).FirstOrDefaultAsync();
        return dto is null ? NotFound() : Ok(dto);
    }

    [HttpGet("categories")]
    public async Task<ActionResult<IReadOnlyList<CategorieBoutiqueDto>>> GetCategories()
    {
        var list = await db.Categories.AsNoTracking()
            .OrderBy(c => c.Nom)
            .Select(c => new CategorieBoutiqueDto(c.Id, c.Nom, c.Description, c.Produits.Count))
            .ToListAsync();
        return Ok(list);
    }
}

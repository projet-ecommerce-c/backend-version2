using System.Linq.Expressions;
using Ecommerce.Api.Data;
using Ecommerce.Api.Dtos;
using Ecommerce.Api.Models;
using Ecommerce.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Ecommerce.Api.Services.AI;
namespace Ecommerce.Api.Controllers.Admin;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/produits")]
public class ProduitsController(
    AppDbContext db,
    IWebHostEnvironment env,
    ProductEmbeddingService productEmbeddingService,
    ILogger<ProduitsController> logger) : ControllerBase
{
    private static readonly string[] ExtensionsAutorisees = [".jpg", ".jpeg", ".png", ".webp"];

    private static readonly Expression<Func<Produit, ProduitDto>> ToDto = p => new ProduitDto(
        p.Id, p.Nom, p.Description, p.QuantiteDisponible, p.Prix, p.Image,
        p.CategorieId, p.Categorie.Nom, p.QuantiteDisponible == 0);

    /// <summary>Liste paginée avec recherche, filtres et tri (sortBy : nom | prix | stock).</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<ProduitDto>>> GetAll(
        [FromQuery] string? search, [FromQuery] int? categorieId,
        [FromQuery] decimal? prixMin, [FromQuery] decimal? prixMax, [FromQuery] bool? enRupture,
        [FromQuery] string sortBy = "nom", [FromQuery] bool desc = false,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 10)
    {
        var query = db.Produits.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim()}%";
            query = query.Where(p => EF.Functions.ILike(p.Nom, pattern));
        }
        if (categorieId.HasValue) query = query.Where(p => p.CategorieId == categorieId.Value);
        if (prixMin.HasValue) query = query.Where(p => p.Prix >= prixMin.Value);
        if (prixMax.HasValue) query = query.Where(p => p.Prix <= prixMax.Value);
        if (enRupture == true) query = query.Where(p => p.QuantiteDisponible == 0);
        if (enRupture == false) query = query.Where(p => p.QuantiteDisponible > 0);

        query = (sortBy.ToLowerInvariant(), desc) switch
        {
            ("prix", false) => query.OrderBy(p => p.Prix),
            ("prix", true) => query.OrderByDescending(p => p.Prix),
            ("stock", false) => query.OrderBy(p => p.QuantiteDisponible),
            ("stock", true) => query.OrderByDescending(p => p.QuantiteDisponible),
            (_, true) => query.OrderByDescending(p => p.Nom),
            _ => query.OrderBy(p => p.Nom)
        };

        return Ok(await query.Select(ToDto).ToPagedAsync(page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProduitDto>> GetById(int id)
    {
        var dto = await db.Produits.AsNoTracking().Where(p => p.Id == id).Select(ToDto).FirstOrDefaultAsync();
        return dto is null ? NotFound() : Ok(dto);
    }


    
[HttpPost]
public async Task<ActionResult<ProduitDto>> Create(
    ProduitRequest req,
    CancellationToken cancellationToken)
{
    if (!await db.Categories.AnyAsync(
        c => c.Id == req.CategorieId,
        cancellationToken))
    {
        return Problem(
            title: "Catégorie introuvable.",
            statusCode: StatusCodes.Status400BadRequest);
    }

    var produit = new Produit
    {
        Nom = req.Nom.Trim(),
        Description = req.Description?.Trim(),
        QuantiteDisponible = req.QuantiteDisponible,
        Prix = req.Prix,
        Image = req.Image?.Trim(),
        CategorieId = req.CategorieId,
        AdministrateurId = User.GetUserId()
    };

    db.Produits.Add(produit);

    // 1. Enregistrer le produit
    await db.SaveChangesAsync(cancellationToken);

    // 2. Générer automatiquement les embeddings
    try
    {
        var result = await productEmbeddingService.IndexAllAsync(
            cancellationToken);

        logger.LogInformation(
            "Indexation AI après création du produit {ProduitId}. Résultat : {Result}",
            produit.Id,
            result);
    }
    catch (Exception ex)
    {
        logger.LogError(
            ex,
            "Impossible de générer l'embedding du produit {ProduitId}",
            produit.Id);
    }

    // 3. Retourner le produit à React
    var dto = await db.Produits
        .AsNoTracking()
        .Where(p => p.Id == produit.Id)
        .Select(ToDto)
        .FirstAsync(cancellationToken);

    return CreatedAtAction(
        nameof(GetById),
        new { id = produit.Id },
        dto);
}


    
[HttpPut("{id:int}")]
public async Task<ActionResult<ProduitDto>> Update(
    int id,
    ProduitRequest req,
    CancellationToken cancellationToken)
{
    var produit = await db.Produits
        .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    if (produit is null)
        return NotFound();

    if (!await db.Categories.AnyAsync(
        c => c.Id == req.CategorieId,
        cancellationToken))
    {
        return Problem(
            title: "Catégorie introuvable.",
            statusCode: StatusCodes.Status400BadRequest);
    }

    produit.Nom = req.Nom.Trim();
    produit.Description = req.Description?.Trim();
    produit.QuantiteDisponible = req.QuantiteDisponible;
    produit.Prix = req.Prix;
    produit.Image = req.Image?.Trim() ?? produit.Image;
    produit.CategorieId = req.CategorieId;

    await db.SaveChangesAsync(cancellationToken);

    // Actualiser l'embedding si le texte descriptif a changé
    try
    {
        await productEmbeddingService.IndexAllAsync(cancellationToken);
    }
    catch (Exception ex)
    {
        logger.LogError(
            ex,
            "Erreur lors de l'actualisation de l'embedding du produit {ProduitId}",
            id);
    }

    var dto = await db.Produits
        .AsNoTracking()
        .Where(p => p.Id == id)
        .Select(ToDto)
        .FirstAsync(cancellationToken);

    return Ok(dto);
}

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var produit = await db.Produits.FirstOrDefaultAsync(p => p.Id == id);
        if (produit is null) return NotFound();

        if (await db.LignesCommande.AnyAsync(l => l.ProduitId == id))
            return Problem(
                title: "Suppression impossible : ce produit figure dans des commandes. Mettez plutôt son stock à 0.",
                statusCode: StatusCodes.Status409Conflict);

        db.Produits.Remove(produit);
        await db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Upload de l'image d'un produit (multipart/form-data, champ "file"). Stockée dans wwwroot/images.</summary>
    [HttpPost("{id:int}/image")]
    [RequestSizeLimit(5_000_000)]
    public async Task<ActionResult<ProduitDto>> UploadImage(int id, IFormFile file)
    {
        var produit = await db.Produits.FirstOrDefaultAsync(p => p.Id == id);
        if (produit is null) return NotFound();

        if (file is null || file.Length == 0)
            return Problem(title: "Fichier manquant.", statusCode: StatusCodes.Status400BadRequest);

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!ExtensionsAutorisees.Contains(ext))
            return Problem(title: "Format non supporté (jpg, jpeg, png, webp).", statusCode: StatusCodes.Status400BadRequest);

        var root = env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot");
        var folder = Path.Combine(root, "images");
        Directory.CreateDirectory(folder);

        var fileName = $"{Guid.NewGuid():N}{ext}";
        await using (var stream = System.IO.File.Create(Path.Combine(folder, fileName)))
        {
            await file.CopyToAsync(stream);
        }

        produit.Image = $"/images/{fileName}";
        await db.SaveChangesAsync();

        var dto = await db.Produits.AsNoTracking().Where(p => p.Id == id).Select(ToDto).FirstAsync();
        return Ok(dto);
    }
}
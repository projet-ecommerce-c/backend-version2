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
[Route("api/admin/categories")]
public class CategoriesController(
    AppDbContext db,
    CategoryEmbeddingService categoryEmbeddingService,
    ProductEmbeddingService productEmbeddingService,
    ILogger<CategoriesController> logger) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CategorieDto>>> GetAll([FromQuery] string? search)
    {
        var query = db.Categories.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim()}%";
            query = query.Where(c => EF.Functions.ILike(c.Nom, pattern));
        }

        var list = await query.OrderBy(c => c.Nom)
            .Select(c => new CategorieDto(c.Id, c.Nom, c.Description, c.Produits.Count))
            .ToListAsync();
        return Ok(list);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<CategorieDto>> GetById(int id)
    {
        var dto = await db.Categories.AsNoTracking().Where(c => c.Id == id)
            .Select(c => new CategorieDto(c.Id, c.Nom, c.Description, c.Produits.Count))
            .FirstOrDefaultAsync();
        return dto is null ? NotFound() : Ok(dto);
    }

   
[HttpPost]
public async Task<ActionResult<CategorieDto>> Create(
    CategorieRequest req,
    CancellationToken cancellationToken)
{
    var nom = req.Nom.Trim();

    if (await db.Categories.AnyAsync(
        c => c.Nom.ToLower() == nom.ToLower(),
        cancellationToken))
    {
        return Problem(
            title: "Une catégorie avec ce nom existe déjà.",
            statusCode: StatusCodes.Status409Conflict);
    }

    var categorie = new Categorie
    {
        Nom = nom,
        Description = req.Description?.Trim(),
        AdministrateurId = User.GetUserId()
    };

    db.Categories.Add(categorie);

    // 1. Enregistrer la catégorie
    await db.SaveChangesAsync(cancellationToken);

    // 2. Générer automatiquement son embedding
    try
    {
        await categoryEmbeddingService.IndexAllAsync(
            cancellationToken);
    }
    catch (Exception ex)
    {
        logger.LogError(
            ex,
            "Impossible de générer l'embedding de la catégorie {CategorieId}",
            categorie.Id);
    }

    return CreatedAtAction(
        nameof(GetById),
        new { id = categorie.Id },
        new CategorieDto(
            categorie.Id,
            categorie.Nom,
            categorie.Description,
            0));
}


    
[HttpPut("{id:int}")]
public async Task<ActionResult<CategorieDto>> Update(
    int id,
    CategorieRequest req,
    CancellationToken cancellationToken)
{
    var categorie = await db.Categories
        .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    if (categorie is null)
        return NotFound();

    var nom = req.Nom.Trim();

    if (await db.Categories.AnyAsync(
        c => c.Id != id && c.Nom.ToLower() == nom.ToLower(),
        cancellationToken))
    {
        return Problem(
            title: "Une catégorie avec ce nom existe déjà.",
            statusCode: StatusCodes.Status409Conflict);
    }

    categorie.Nom = nom;
    categorie.Description = req.Description?.Trim();

    // 1. Enregistrer les modifications
    await db.SaveChangesAsync(cancellationToken);

    // 2. Actualiser l'embedding de la catégorie
    try
    {
        await categoryEmbeddingService.IndexAllAsync(
            cancellationToken);

        // 3. Actualiser les embeddings des produits
        // car le nom ou la description de leur catégorie
        // peut avoir changé.
        await productEmbeddingService.IndexAllAsync(
            cancellationToken);
    }
    catch (Exception ex)
    {
        logger.LogError(
            ex,
            "Erreur lors de l'actualisation des embeddings de la catégorie {CategorieId}",
            id);
    }

    var count = await db.Produits.CountAsync(
        p => p.CategorieId == id,
        cancellationToken);

    return Ok(new CategorieDto(
        categorie.Id,
        categorie.Nom,
        categorie.Description,
        count));
}


    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var categorie = await db.Categories.FirstOrDefaultAsync(c => c.Id == id);
        if (categorie is null) return NotFound();

        if (await db.Produits.AnyAsync(p => p.CategorieId == id))
            return Problem(
                title: "Suppression impossible : cette catégorie contient des produits.",
                statusCode: StatusCodes.Status409Conflict);

        db.Categories.Remove(categorie);
        await db.SaveChangesAsync();
        return NoContent();
    }
}

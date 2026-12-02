using Ecommerce.Api.Data;
using Ecommerce.Api.Dtos;
using Ecommerce.Api.Dtos.EspaceClient;
using Ecommerce.Api.Models;
using Ecommerce.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Api.Controllers.EspaceClient;

[ApiController]
[Authorize(Roles = "Client")]
[ClientActif]
[Route("api/client/adresses")]
public class AdressesController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AdresseDto>>> GetAll()
    {
        var uid = User.GetUserId();
        var list = await db.Adresses.AsNoTracking()
            .Where(a => a.ClientId == uid)
            .OrderBy(a => a.Id)
            .Select(a => new AdresseDto(a.Id, a.Rue, a.NumeroMaison, a.CodePostal, a.Ville, a.Pays))
            .ToListAsync();
        return Ok(list);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<AdresseDto>> GetById(int id)
    {
        var uid = User.GetUserId();
        var a = await db.Adresses.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.ClientId == uid);
        return a is null ? NotFound() : Ok(ToDto(a));
    }

    [HttpPost]
    public async Task<ActionResult<AdresseDto>> Create(AdresseRequest req)
    {
        var adresse = new Adresse { ClientId = User.GetUserId() };
        Apply(adresse, req);
        db.Adresses.Add(adresse);
        await db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id = adresse.Id }, ToDto(adresse));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<AdresseDto>> Update(int id, AdresseRequest req)
    {
        var uid = User.GetUserId();
        var adresse = await db.Adresses.FirstOrDefaultAsync(a => a.Id == id && a.ClientId == uid);
        if (adresse is null) return NotFound();

        Apply(adresse, req);
        await db.SaveChangesAsync();
        return Ok(ToDto(adresse));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var uid = User.GetUserId();
        var adresse = await db.Adresses.FirstOrDefaultAsync(a => a.Id == id && a.ClientId == uid);
        if (adresse is null) return NotFound();

        if (await db.Commandes.AnyAsync(c => c.AdresseLivraisonId == id))
            return Problem(
                title: "Suppression impossible : cette adresse est utilisée par une commande.",
                statusCode: StatusCodes.Status409Conflict);

        db.Adresses.Remove(adresse);
        await db.SaveChangesAsync();
        return NoContent();
    }

    private static void Apply(Adresse a, AdresseRequest r)
    {
        a.Rue = r.Rue.Trim();
        a.NumeroMaison = r.NumeroMaison.Trim();
        a.CodePostal = r.CodePostal.Trim();
        a.Ville = r.Ville.Trim();
        a.Pays = r.Pays.Trim();
    }

    private static AdresseDto ToDto(Adresse a) => new(a.Id, a.Rue, a.NumeroMaison, a.CodePostal, a.Ville, a.Pays);
}

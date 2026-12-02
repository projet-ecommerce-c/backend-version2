using Ecommerce.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Api.Services;

/// <summary>
/// Refuse les requêtes d'un client dont le compte a été désactivé par l'admin,
/// même si son token JWT est encore valide.
/// </summary>
public class ClientActifFilter(AppDbContext db) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated == true && user.IsInRole("Client"))
        {
            var id = user.GetUserId();
            if (!await db.Clients.AnyAsync(c => c.Id == id && c.EstActif))
            {
                context.Result = new ObjectResult(new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "Compte désactivé ou introuvable."
                })
                { StatusCode = StatusCodes.Status403Forbidden };
                return;
            }
        }
        await next();
    }
}

public class ClientActifAttribute() : TypeFilterAttribute(typeof(ClientActifFilter));

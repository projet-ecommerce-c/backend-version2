using Ecommerce.Api.Services.AI;
using Microsoft.AspNetCore.Mvc;

namespace Ecommerce.Api.Controllers;

[ApiController]
[Route("api/embeddings")]
public class EmbeddingController : ControllerBase
{
    private readonly ProductEmbeddingService _productEmbeddingService;

    public EmbeddingController(ProductEmbeddingService productEmbeddingService)
    {
        _productEmbeddingService = productEmbeddingService;
    }

    [HttpPost("products/index")]
    public async Task<IActionResult> IndexProducts(CancellationToken cancellationToken)
    {
        var result = await _productEmbeddingService.IndexAllAsync(cancellationToken);

        return Ok(new
        {
            success = true,
            message = "Indexation des produits terminée.",
            result
        });
    }
}
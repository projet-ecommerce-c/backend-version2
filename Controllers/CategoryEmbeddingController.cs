
using Ecommerce.Api.Services.AI;
using Microsoft.AspNetCore.Mvc;

namespace Ecommerce.Api.Controllers;

[ApiController]
[Route("api/embeddings/categories")]
public class CategoryEmbeddingController : ControllerBase
{
    private readonly CategoryEmbeddingService _service;

    public CategoryEmbeddingController(
        CategoryEmbeddingService service)
    {
        _service = service;
    }

    [HttpPost("index")]
    public async Task<IActionResult> IndexCategories(
        CancellationToken cancellationToken)
    {
        var result = await _service.IndexAllAsync(
            cancellationToken);

        return Ok(new
        {
            success = true,
            message = "Indexation des catégories terminée.",
            result
        });
    }
}

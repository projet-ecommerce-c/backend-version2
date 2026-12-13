
using Ecommerce.Api.Services.AI;
using Microsoft.AspNetCore.Mvc;

namespace Ecommerce.Api.Controllers;

[ApiController]
[Route("api/products")]
public class ProductSemanticSearchController : ControllerBase
{
    private readonly ProductSemanticSearchService _searchService;

    public ProductSemanticSearchController(
        ProductSemanticSearchService searchService)
    {
        _searchService = searchService;
    }

    public class SemanticSearchRequest
    {
        public string Query { get; set; } = string.Empty;
    }

    [HttpPost("semantic-search")]
    public async Task<IActionResult> SemanticSearch(
        [FromBody] SemanticSearchRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Query))
        {
            return BadRequest(new
            {
                success = false,
                message = "La recherche est obligatoire."
            });
        }

        var result = await _searchService.SearchAsync(
            request.Query, cancellationToken);

        return Ok(new
        {
            success = true,
            result
        });
    }
}


using Ecommerce.Api.Services.AI;
using Microsoft.AspNetCore.Mvc;

namespace Ecommerce.Api.Controllers.AI;

[ApiController]
[Route("api/ai/test")]
public class OllamaTestController : ControllerBase
{
    private readonly OllamaClient _ollama;

    public OllamaTestController(OllamaClient ollama)
    {
        _ollama = ollama;
    }

    [HttpPost("chat")]
    public async Task<IActionResult> TestChat(
        [FromBody] ChatTestRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var systemPrompt = """
Tu es l'assistant commercial de MaisonShop.

Règles :
- Réponds exclusivement en français.
- Réponds directement au client en 1 ou 2 phrases.
- Ne montre jamais ton raisonnement interne.
- Ne décris jamais tes étapes de réflexion.
- Ne fabrique jamais de produits, de prix ou de stocks.
- Si le client demande un produit, demande ses critères si nécessaire.
- N'affirme jamais qu'un produit est disponible sans consulter le catalogue.
""";

            var result = await _ollama.ChatAsync(
                systemPrompt,
                request.Message,
                cancellationToken);

            return Ok(new
            {
                success = true,
                model = "qwen3:4b",
                response = result
            });
        }
        catch (Exception ex)
        {
            return StatusCode(502, new
            {
                success = false,
                message = "Erreur de communication avec Ollama.",
                detail = ex.Message
            });
        }
    }

    [HttpPost("embedding")]
    public async Task<IActionResult> TestEmbedding(
        [FromBody] EmbeddingTestRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var vector = await _ollama.EmbedAsync(
                request.Text,
                cancellationToken);

            return Ok(new
            {
                success = true,
                model = "bge-m3",
                dimensions = vector.Length,
                preview = vector.Take(5)
            });
        }
        catch (Exception ex)
        {
            return StatusCode(502, new
            {
                success = false,
                message = "Erreur de génération d'embedding.",
                detail = ex.Message
            });
        }
    }
}

public record ChatTestRequest(string Message);
public record EmbeddingTestRequest(string Text);

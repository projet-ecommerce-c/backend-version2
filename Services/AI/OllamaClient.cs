
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace Ecommerce.Api.Services.AI;

public class OllamaClient
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;

    public OllamaClient(
        HttpClient httpClient,
        IConfiguration configuration)
    {
        _httpClient = httpClient;
        _configuration = configuration;
    }

    // Qwen3 : compréhension des demandes des clients
    public async Task<string> ChatAsync(
        string systemPrompt,
        string userMessage,
        CancellationToken cancellationToken = default)
    {
        var model = _configuration["AI:Ollama:ChatModel"]
                    ?? "qwen3:4b";

        var request = new
        {
            model,

            messages = new[]
            {
                new
                {
                    role = "system",
                    content = systemPrompt
                },
                new
                {
                    role = "user",
                    content = userMessage
                }
            },

            stream = false,
            think = false,
            keep_alive = "5m",

            options = new
            {
                num_predict = 150,
                num_ctx = 2048,
                temperature = 0.2
            }
        };

        using var response = await _httpClient.PostAsJsonAsync(
            "/api/chat",
            request,
            cancellationToken);

        response.EnsureSuccessStatusCode();

        var result = await response.Content
            .ReadFromJsonAsync<ChatResponse>(
                cancellationToken: cancellationToken);

        var content = result?.Message?.Content?.Trim();

if (string.IsNullOrWhiteSpace(content))
{
    throw new InvalidOperationException(
        "Ollama a terminé sans produire de réponse visible. " +
        "Vérifie le paramètre think et le modèle utilisé.");
}

return content;

    }

    // BGE-M3 : génération des embeddings des produits
    public async Task<float[]> EmbedAsync(
        string input,
        CancellationToken cancellationToken = default)
    {
        var model = _configuration["AI:Ollama:EmbeddingModel"]
                    ?? "bge-m3";

        var request = new
        {
            model,
            input,
            keep_alive = "5m"
        };

        using var response = await _httpClient.PostAsJsonAsync(
            "/api/embed",
            request,
            cancellationToken);

        response.EnsureSuccessStatusCode();

        var result = await response.Content
            .ReadFromJsonAsync<EmbeddingResponse>(
                cancellationToken: cancellationToken);

        var embedding = result?.Embeddings?.FirstOrDefault();

        if (embedding is null || embedding.Length != 1024)
        {
            throw new InvalidOperationException(
                $"Embedding invalide. Dimension reçue : " +
                $"{embedding?.Length ?? 0}, attendue : 1024.");
        }

        return embedding;
    }

    private sealed class ChatResponse
    {
        [JsonPropertyName("message")]
        public ChatMessage? Message { get; set; }
    }

    private sealed class ChatMessage
    {
        [JsonPropertyName("content")]
        public string? Content { get; set; }
    }

    private sealed class EmbeddingResponse
    {
        [JsonPropertyName("embeddings")]
        public float[][]? Embeddings { get; set; }
    }
}

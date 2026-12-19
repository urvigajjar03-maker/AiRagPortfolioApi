using AiRagPortfolioApi.Model;
using AiRagPortfolioApi.Services;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Embeddings;
using System.Text.Json;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Swagger સેટઅપ
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// appsettings.json માંથી Gemini Keys વાંચવી
var apiKey = builder.Configuration["AiSettings:ApiKey"]!;
var chatModel = builder.Configuration["AiSettings:ChatModel"]!;
var embeddingModel = builder.Configuration["AiSettings:EmbeddingModel"]!;

// Semantic Kernel + Google Gemini સેટઅપ
var kernelBuilder = builder.Services.AddKernel();
#pragma warning disable SKEXP0070
kernelBuilder.AddGoogleAIGeminiChatCompletion(chatModel, apiKey);
kernelBuilder.AddGoogleAIEmbeddingGeneration(embeddingModel, apiKey);
#pragma warning restore SKEXP0070

// In-Memory Vector Store (RAM માં સેવ થશે)
builder.Services.AddSingleton<List<DocumentChunk>>();
builder.Services.AddSingleton<PdfService>();

var app = builder.Build();

app.UseSwagger(c =>
{
    c.SerializeAsV2 = true;
});
app.UseSwaggerUI();

const string collectionName = "hr_policy_docs";

app.MapPost("/api/rag/upload", async (
    IFormFile file,
    PdfService pdfService,
    List<DocumentChunk> memoryDb,
    ITextEmbeddingGenerationService embeddingService) =>
{
    if (file == null || file.Length == 0)
        return Results.BadRequest("Please upload your PDF file.");

    using var stream = file.OpenReadStream();
    var chunks = pdfService.ExtractChunks(stream, chunkSize: 150);

    foreach (var text in chunks)
    {
        var embedding = await embeddingService.GenerateEmbeddingAsync(text);

        memoryDb.Add(new DocumentChunk
        {
            FileName = file.FileName,
            Text = text,
            Embedding = embedding
        });
    }

    return Results.Ok(new { message = $"{file.FileName} added sucessfully..!", totalChunks = chunks.Count });
}).DisableAntiforgery();

app.MapPost("/api/rag/ask", async (
    AskRequest request,
    List<DocumentChunk> memoryDb,
    ITextEmbeddingGenerationService embeddingService,
    IConfiguration config) =>
{
    if (memoryDb.Count == 0)
        return Results.BadRequest("First, please upload the PDF file.");

    var apiKey = config["AiSettings:ApiKey"]!;
    var chatModel = config["AiSettings:ChatModel"]!;

    chatModel = chatModel.Replace("models/", "").Trim();

    var questionVector = await embeddingService.GenerateEmbeddingAsync(request.Question);

    var topChunks = memoryDb
        .Select(c => new { Chunk = c, Score = CosineSimilarity(questionVector.Span, c.Embedding.Span) })
        .OrderByDescending(x => x.Score)
        .Take(3)
        .Select(x => x.Chunk.Text);

    var context = string.Join("\n---\n", topChunks);

    var prompt = $"""
        You are an HR assistant. Answer the user's question using ONLY the context provided below.
        If the answer is not in the context, say "I don't have enough information in the uploaded document."

        Context:
        {context}

        Question: {request.Question}
        """;

    var url = $"https://generativelanguage.googleapis.com/v1beta/models/{chatModel}:generateContent?key={apiKey}";

    var payload = new
    {
        contents = new[]
        {
            new { parts = new[] { new { text = prompt } } }
        }
    };

    using var http = new HttpClient();
    var jsonBody = JsonSerializer.Serialize(payload);
    var response = await http.PostAsync(url, new StringContent(jsonBody, Encoding.UTF8, "application/json"));
    var responseText = await response.Content.ReadAsStringAsync();

    if (!response.IsSuccessStatusCode)
    {
        return Results.Problem($"Gemini API Error ({response.StatusCode}) on URL [{chatModel}]: {responseText}");
    }

    using var doc = JsonDocument.Parse(responseText);
    var answer = doc.RootElement
        .GetProperty("candidates")[0]
        .GetProperty("content")
        .GetProperty("parts")[0]
        .GetProperty("text")
        .GetString();

    return Results.Ok(new { question = request.Question, modelUsed = chatModel, answer });
});

app.Run();

static float CosineSimilarity(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
{
    float dot = 0, normA = 0, normB = 0;
    for (int i = 0; i < a.Length; i++)
    {
        dot += a[i] * b[i];
        normA += a[i] * a[i];
        normB += b[i] * b[i];
    }
    return dot / (MathF.Sqrt(normA) * MathF.Sqrt(normB));
}

public record AskRequest(string Question);


//To Check Create api Link : https://aistudio.google.com/u/1/api-keys
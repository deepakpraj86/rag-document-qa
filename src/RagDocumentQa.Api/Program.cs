using Microsoft.AspNetCore.Http.Features;
using RagDocumentQa.Api.Rag;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<RagOptions>(builder.Configuration.GetSection("Rag"));
builder.Services.AddSingleton<IVectorStore, InMemoryVectorStore>();
builder.Services.AddSingleton<DocumentService>();
builder.Services.AddSingleton<QaService>();
builder.Services.AddRagModels(builder.Configuration);

builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? ["http://localhost:5173"])
        .AllowAnyHeader()
        .AllowAnyMethod()));

builder.Services.Configure<FormOptions>(options =>
    options.MultipartBodyLengthLimit = builder.Configuration.GetValue("Rag:MaxUploadBytes", 1_048_576));

var app = builder.Build();

app.UseCors();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));

app.MapGet("/api/documents", (DocumentService documents) => Results.Ok(documents.List()));

app.MapPost("/api/documents", async (IFormFile file, DocumentService documents, IConfiguration config, CancellationToken ct) =>
{
    var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
    if (extension is not (".txt" or ".md"))
        return Results.BadRequest(new { error = "Only .txt and .md files are supported." });

    var maxBytes = config.GetValue("Rag:MaxUploadBytes", 1_048_576);
    if (file.Length == 0 || file.Length > maxBytes)
        return Results.BadRequest(new { error = $"Files must be between 1 byte and {maxBytes} bytes." });

    using var reader = new StreamReader(file.OpenReadStream());
    var text = await reader.ReadToEndAsync(ct);

    try
    {
        var info = await documents.IngestAsync(Path.GetFileName(file.FileName), text, ct);
        return Results.Ok(info);
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
}).DisableAntiforgery();

app.MapDelete("/api/documents/{id}", (string id, DocumentService documents) =>
    documents.Delete(id) ? Results.NoContent() : Results.NotFound());

app.MapPost("/api/ask", async (AskRequest request, QaService qa, CancellationToken ct) =>
{
    try
    {
        return Results.Ok(await qa.AskAsync(request.Question, ct));
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.Run();

public sealed record AskRequest(string Question);

// Lets the integration tests host the app with WebApplicationFactory.
public partial class Program;

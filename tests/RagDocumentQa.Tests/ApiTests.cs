using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RagDocumentQa.Api.Rag;
using Xunit;

namespace RagDocumentQa.Tests;

/// <summary>Runs the real API pipeline with the Semantic Kernel model services replaced by fakes.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public FakeChatService Chat { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmbeddingService>();
            services.RemoveAll<IChatService>();
            services.AddSingleton<IEmbeddingService>(new FakeEmbeddingService());
            services.AddSingleton<IChatService>(Chat);
        });
    }
}

public class ApiTests
{
    private const string Notes = "The quarterly review is on Friday at ten in the small meeting room.";

    private static MultipartFormDataContent Upload(string fileName, string content)
    {
        var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(content)), "file", fileName);
        return form;
    }

    [Fact]
    public async Task Health_endpoint_reports_ok()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Uploaded_text_can_be_asked_about_and_returns_citations()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var upload = await client.PostAsync("/api/documents", Upload("notes.txt", Notes));
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);

        var ask = await client.PostAsJsonAsync("/api/ask", new { question = "When is the quarterly review?" });
        Assert.Equal(HttpStatusCode.OK, ask.StatusCode);

        var body = await ask.Content.ReadFromJsonAsync<AskBody>();
        Assert.NotNull(body);
        Assert.Equal("The answer is in the notes [1].", body!.Text);
        Assert.NotEmpty(body.Citations);
        Assert.Equal("notes.txt", body.Citations[0].Source);
        Assert.Single(factory.Chat.Calls);
    }

    [Fact]
    public async Task Unsupported_file_types_are_rejected()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsync("/api/documents", Upload("report.pdf", "%PDF-1.4"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Blank_questions_are_rejected()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/ask", new { question = "   " });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Deleting_a_document_removes_it_and_a_second_delete_is_not_found()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var upload = await client.PostAsync("/api/documents", Upload("notes.txt", Notes));
        var info = await upload.Content.ReadFromJsonAsync<DocumentBody>();

        var first = await client.DeleteAsync($"/api/documents/{info!.Id}");
        var second = await client.DeleteAsync($"/api/documents/{info.Id}");
        var list = await client.GetFromJsonAsync<List<DocumentBody>>("/api/documents");

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, second.StatusCode);
        Assert.Empty(list!);
    }

    private sealed record AskBody(string Text, List<CitationBody> Citations);

    private sealed record CitationBody(int Number, string Source, int ChunkIndex, string Excerpt, float Score);

    private sealed record DocumentBody(string Id, string Source, int ChunkCount);
}
